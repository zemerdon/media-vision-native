using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace MediaVision.Common.EnvironmentInfo
{
    // A durable, nonsecret journal shared by Core and the detached updater.
    // It lives outside the temporary update sandbox and the rollback snapshot.
    public sealed class NativeUpdateProgress : IDisposable
    {
        private readonly string _path;
        private readonly FileStream _lease;
        private readonly Snapshot _snapshot;

        public sealed class Snapshot
        {
            public string State { get; set; } = "idle";
            public string Stage { get; set; }
            public string TargetVersion { get; set; }
            public DateTime StartedUtc { get; set; }
            public DateTime UpdatedUtc { get; set; }
            public int ProcessId { get; set; }
            public string ProcessIdentity { get; set; }
            public string Owner { get; set; }
            public long ProcessedBytes { get; set; }
            public long TotalBytes { get; set; }
            public bool ProcessRunning { get; set; }
            public bool RequiresRecovery { get; set; }
        }

        private static string Journal(string appData) => Path.Combine(appData, ".mv-native-update.json");

        private static Snapshot Load(string appData)
        {
            try
            {
                return JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(Journal(appData))) ?? new Snapshot();
            }
            catch (FileNotFoundException)
            {
                return new Snapshot();
            }
            catch (DirectoryNotFoundException)
            {
                return new Snapshot();
            }
            catch (JsonException)
            {
                return new Snapshot { State = "unknown", Stage = "Update status is unreadable; inspect update logs." };
            }
            catch (IOException)
            {
                return new Snapshot { State = "unknown", Stage = "Update status is unavailable; inspect update logs." };
            }
            catch (UnauthorizedAccessException)
            {
                return new Snapshot { State = "unknown", Stage = "Update status is unavailable; inspect update logs." };
            }
        }

        private static string Identity(Process process)
        {
            if (OsInfo.IsLinux)
            {
                // The kernel start tick plus boot ID distinguishes PID reuse
                // and reboot, independently of wall-clock adjustments.
                var stat = File.ReadAllText($"/proc/{process.Id}/stat");
                var fields = stat.Substring(stat.LastIndexOf(')') + 2).Split(' ');
                if (fields[0] == "Z" || fields[0] == "X")
                {
                    return null;
                }

                return File.ReadAllText("/proc/sys/kernel/random/boot_id").Trim() + ":" + fields[19];
            }

            return process.StartTime.ToUniversalTime().Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static Snapshot Read(string appData)
        {
            var value = Load(appData);
            if (value.State != "running")
            {
                value.ProcessRunning = false;
                return value;
            }

            value.ProcessRunning = false;

            try
            {
                using var process = Process.GetProcessById(value.ProcessId);
                value.ProcessRunning = !process.HasExited &&
                    !string.IsNullOrEmpty(value.ProcessIdentity) && Identity(process) == value.ProcessIdentity;
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
                value.State = "unknown";
                value.ProcessRunning = false;
                return value;
            }

            // Handoff has a short bounded grace period. A surviving Core PID
            // alone cannot prove its detached updater actually started.
            if (!value.ProcessRunning ||
                (value.Stage == "Launching detached updater" && value.Owner == "core" &&
                 DateTime.UtcNow - value.UpdatedUtc > TimeSpan.FromSeconds(30)))
            {
                value.State = "interrupted";
                value.ProcessRunning = false;
            }

            return value;
        }

        public NativeUpdateProgress(string appData, string targetVersion, bool detached = false)
        {
            _path = Journal(appData);
            var lockPath = Path.Combine(appData, ".mv-native-update.lock");
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    _lease = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    break;
                }
                catch (IOException) when (detached && attempt < 100)
                {
                    Thread.Sleep(100);
                }
            }

            try
            {
                var prior = Read(appData);
                var handoff = detached && prior.State == "running" &&
                    prior.Stage == "Launching detached updater" && prior.TargetVersion == targetVersion;
                if ((prior.RequiresRecovery || prior.State == "unknown") && !handoff)
                {
                    throw new InvalidOperationException("Previous update was interrupted during installation or rollback. Preserve the rollback snapshot and inspect update logs before recovery.");
                }

                if (prior.State == "running" && !handoff)
                {
                    throw new InvalidOperationException("A native Media Vision update is already running.");
                }

                using var process = Process.GetCurrentProcess();
                _snapshot = new Snapshot
                {
                    State = "running",
                    TargetVersion = targetVersion,
                    StartedUtc = handoff ? prior.StartedUtc : DateTime.UtcNow,
                    ProcessId = process.Id,
                    ProcessIdentity = Identity(process),
                    Owner = detached ? "updater" : "core",
                    ProcessRunning = true
                };
                _snapshot.Stage = detached ? "Verifying detached updater" : "Preparing native update";
                _snapshot.UpdatedUtc = DateTime.UtcNow;
                Save();
            }
            catch
            {
                _lease.Dispose();
                throw;
            }
        }

        public void Report(string stage, long processed = 0, long total = 0)
        {
            _snapshot.Stage = stage;
            if (stage == "Installing application files")
            {
                // This transition must be durable BEFORE replacing any files.
                _snapshot.RequiresRecovery = true;
                _snapshot.UpdatedUtc = DateTime.UtcNow;
                Save();
            }

            _snapshot.ProcessedBytes = Math.Max(0, processed);
            _snapshot.TotalBytes = Math.Max(0, total);
            _snapshot.UpdatedUtc = DateTime.UtcNow;

            // A telemetry write error must never prevent rollback or mask
            // the original updater failure. Initial journal creation is
            // mandatory; later writes are best effort.
            try
            {
                Save();
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public void Handoff(Process process)
        {
            if (process == null)
            {
                return;
            }

            try
            {
                _snapshot.ProcessId = process.Id;
                _snapshot.ProcessIdentity = Identity(process);
                _snapshot.Owner = "updater";
                Report("Launching detached updater");
            }
            catch (InvalidOperationException)
            {
                Finish("failed", "Detached updater exited during startup");
            }
            catch (IOException)
            {
                Finish("failed", "Detached updater exited during startup");
            }
        }

        public void Finish(string state, string stage)
        {
            _snapshot.State = state;
            if (state == "completed" || state == "rolledBack")
            {
                _snapshot.RequiresRecovery = false;
            }

            _snapshot.ProcessRunning = false;
            Report(stage);
        }

        private void Save()
        {
            var temporary = _path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(_snapshot));
                File.Move(temporary, _path, true);
            }
            finally
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        public void Dispose()
        {
            try
            {
                if (_snapshot.State == "running" && _snapshot.Stage != "Launching detached updater")
                {
                    Finish("failed", "Update failed; inspect update logs.");
                }
            }
            finally
            {
                _lease.Dispose();
            }
        }
    }
}
