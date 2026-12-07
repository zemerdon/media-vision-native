// CA3003 does not recognize Guid.ToString("N") as path sanitization.
// Disk paths are strictly appData/NativeImportJobs/{normalizedGuid}.json,
// and all externally provided IDs pass Guid.TryParseExact before use.
#pragma warning disable CA3003, SA1117, SA1501, SA1515
using System.Text.Json;

namespace MediaVision.Api.V5.System.Backup;

/// <summary>
/// A bounded, disk-recoverable receipt for a user-confirmed native import.
/// An interrupted operation is NEVER automatically retried: the SQLite
/// transaction may have committed before a process died. A new preview and
/// explicit confirmation are required before any new operation.
/// </summary>
public sealed class NativeImportJobReceipt
{
    public string JobId { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public string State { get; set; } = "queued";
    public string Phase { get; set; } = "Queued";
    public int? Percent { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string? Message { get; set; }
    public NativeBackupImportResultResource? Result { get; set; }
}

public static class NativeImportJobStore
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, NativeImportJobReceipt> Active = new();

    private static string DirectoryFor(string appData) => Path.Combine(appData, "NativeImportJobs");

    private static string JobPath(string appData, Guid jobId) =>
        Path.Combine(DirectoryFor(appData), jobId.ToString("N") + ".json");

    private static void Write(string appData, NativeImportJobReceipt receipt)
    {
        if (!Guid.TryParseExact(receipt.JobId, "N", out var verifiedId))
        {
            throw new InvalidOperationException("Invalid native import job identity.");
        }

        receipt.JobId = verifiedId.ToString("N");
        var dir = DirectoryFor(appData);
        Directory.CreateDirectory(dir);
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite |
                                     UnixFileMode.UserExecute);
        }

        var target = JobPath(appData, verifiedId);
        var temp = target + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(receipt));
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(temp, target, true);
    }

    private static NativeImportJobReceipt? Read(string appData, Guid verifiedId)
    {
        var jobId = verifiedId.ToString("N");
        if (Active.TryGetValue(jobId, out var active))
        {
            return active;
        }

        var path = JobPath(appData, verifiedId);
        if (!File.Exists(path))
        {
            return null;
        }

        var saved = JsonSerializer.Deserialize<NativeImportJobReceipt>(File.ReadAllText(path));
        if (saved == null || saved.JobId != jobId)
        {
            return null;
        }

        if (saved.State is "running" or "queued")
        {
            saved.State = "interrupted";
            saved.Phase = "Interrupted; check the destination before a new preview";
            saved.Percent = null;
            saved.Message = "Import completion is unknown after restart. Inspect target records and re-preview before explicitly retrying.";
            saved.UpdatedUtc = DateTime.UtcNow;
            Write(appData, saved);

            // A crashed process cannot resume its staged source archive.
            // Destroy any orphaned upload copy, keeping only the safe receipt.
            foreach (var extension in new[] { ".zip", ".db" })
            {
                var staged = Path.Combine(DirectoryFor(appData), jobId + extension);
                if (File.Exists(staged))
                {
                    File.Delete(staged);
                }
            }
        }

        return saved;
    }

    public static NativeImportJobReceipt? Get(string appData, Guid jobId)
    {
        lock (Sync)
        {
            return Read(appData, jobId);
        }
    }

    public static NativeImportJobReceipt? Latest(string appData, string source)
    {
        lock (Sync)
        {
            var dir = DirectoryFor(appData);
            if (!Directory.Exists(dir))
            {
                return null;
            }

            return Directory.EnumerateFiles(dir, "*.json", SearchOption.TopDirectoryOnly)
                                .Select(file => Guid.TryParseExact(
                    Path.GetFileNameWithoutExtension(file), "N", out var id)
                    ? Read(appData, id) : null)
                .Where(job => job != null && job.Source == source)
                .OrderByDescending(job => job!.StartedUtc)
                .FirstOrDefault();
        }
    }

    public static NativeImportJobReceipt Start(
        string appData,
        string requestId,
        string fingerprint,
        string source,
        string target,
        string uploadedPath,
        Func<string, string, NativeBackupImportResultResource> import)
    {
        if (!Guid.TryParse(requestId, out _))
        {
            throw new ArgumentException("A unique import request ID is required.");
        }

        NativeImportJobReceipt job;
        string staged;
        lock (Sync)
        {
            var dir = DirectoryFor(appData);
            Directory.CreateDirectory(dir);
            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite |
                                         UnixFileMode.UserExecute);
            }

            // Deduplicate retries, including retries after a lost HTTP response.
            // Do not deduplicate separate explicitly confirmed import requests.
            foreach (var file in Directory.EnumerateFiles(dir, "*.json")
                         .OrderByDescending(File.GetLastWriteTimeUtc).Take(100))
            {
                var existing = Guid.TryParseExact(
                    Path.GetFileNameWithoutExtension(file), "N", out var id)
                    ? Read(appData, id) : null;
                if (existing?.RequestId != requestId)
                {
                    continue;
                }

                if (existing.Fingerprint != fingerprint)
                {
                    throw new InvalidOperationException("Import request ID was reused for a different source or options.");
                }

                return existing;
            }

            if (Active.Values.Any(value => value.State is "queued" or "running"))
            {
                throw new InvalidOperationException("Another native import is still running. Check its job status first.");
            }

            job = new NativeImportJobReceipt
            {
                JobId = Guid.NewGuid().ToString("N"),
                RequestId = requestId,
                Fingerprint = fingerprint,
                Source = source,
                Target = target
            };
            staged = Path.Combine(dir, job.JobId + Path.GetExtension(uploadedPath).ToLowerInvariant());
            File.Copy(uploadedPath, staged);
            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(staged, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            Write(appData, job);
            Active[job.JobId] = job;
        }

        _ = Task.Run(() =>
        {
            try
            {
                Report(appData, job.JobId, "running", "Revalidating source and destination", 5);
                var result = import(staged, job.JobId);
                lock (Sync)
                {
                    job.Result = result;
                    job.State = "completed";
                    job.Phase = "Committed and completed";
                    job.Percent = 100;
                    job.UpdatedUtc = DateTime.UtcNow;
                    Write(appData, job);
                }
            }
            catch (Exception error)
            {
                global::System.Diagnostics.Trace.TraceError(
                    "Native import job {0} failed: {1}", job.JobId, error);
                // No retry and no raw exception text in the public receipt.
                // The server logs retain the detailed exception.
                Report(appData, job.JobId, "failed",
                    "Import failed; review destination state before retrying", null);
            }
            finally
            {
                try { File.Delete(staged); } catch (IOException) { }

                lock (Sync)
                {
                    Active.Remove(job.JobId);
                }
            }
        });

        return job;
    }

    public static void Report(
        string appData, string jobId, string state, string phase, int? percent)
    {
        lock (Sync)
        {
            if (!Active.TryGetValue(jobId, out var job))
            {
                return;
            }

            job.State = state;
            job.Phase = phase;
            job.Percent = percent;
            job.UpdatedUtc = DateTime.UtcNow;
            Write(appData, job);
        }
    }
}
