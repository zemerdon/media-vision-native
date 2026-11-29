#pragma warning disable SA1117, SA1503, SA1513, SA1501, SA1519, SA1408, SA1214, CA1849, CA2016, SA1107, CA3003
using System.Collections.Concurrent;
using System.Data.SQLite;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Backup;
using MediaVision.Core.Configuration;

namespace MediaVision.Api.V5.System.Backup;

public sealed class RecoverySelection
{
    public bool Core { get; set; } = true;
    public bool MediaCover { get; set; } = true;
    public bool CustomState { get; set; } = true;

    // Retained for reading historical multi-product bundles only.
    // New Media Vision backups never include independent product data.
    public bool ApiConfig { get; set; }
    public bool Imdb { get; set; }
    public bool Artwork { get; set; }
}

public sealed record RecoveryEntry(string Id, string Name, long Bytes, string Sha256);
public sealed record RecoveryManifest(
    int SchemaVersion, string Product, string CoreVersion, DateTime CreatedUtc,
    RecoverySelection Selection, RecoveryEntry[] Entries);

/// <summary>
/// One bounded independent-component recovery operation at a time.
/// Core owns only its data. Independently authenticated API operations
/// use fixed paths and API-owned validation; MVArtwork safe-merges itself.
/// </summary>
public static class ComponentRecoveryCoordinator
{
    private const long MaximumBundle = 36L * 1024 * 1024 * 1024;
    private static readonly SemaphoreSlim Operation = new(1, 1);
    private static readonly ConcurrentDictionary<string, RecoveryJob> Jobs = new();
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public sealed class RecoveryJob
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public string Kind { get; init; } = "backup";
        public string Directory { get; init; } = "";
        public DateTime CreatedUtc { get; } = DateTime.UtcNow;
        public object Sync { get; } = new();
        public string State = "preparing";
        public string Stage = "Preparing component recovery";
        public long Processed;
        public long Total;
        public bool RestartCoreRequired;
        public bool RestartApiRequired;
        public string Error = "";
        public readonly List<string> Activity = [];
        public RecoveryManifest? Manifest;
        public string? BundlePath;
        public bool StreamedDownload;
        public int ActiveTransfers;

        public void Update(string stage, long processed = 0, long total = 0)
        {
            lock (Sync)
            {
                if (Stage != stage)
                {
                    Stage = stage;
                    if (Activity.Count >= 80) Activity.RemoveAt(0);
                    Activity.Add(stage);
                }

                Processed = processed;
                Total = total;
            }
        }

        public object Snapshot()
        {
            lock (Sync)
            {
                return new
                {
                    id = Id, kind = Kind, state = State, stage = Stage,
                    processedBytes = Processed, totalBytes = Total,
                    percent = Total > 0 ? (int?)Math.Min(100,
                        (long)((decimal)Processed * 100 / Total)) : null,
                    activity = Activity.ToArray(),
                    manifest = Manifest,
                    components = Manifest?.Entries.Select(e => e.Id).ToArray() ?? [],
                    canDownload = State == "completed" && Kind == "backup",
                    restartCoreRequired = RestartCoreRequired,
                    restartApiRequired = RestartApiRequired,
                    error = Error
                };
            }
        }

        public void SetState(string state, string stage, string? error = null)
        {
            lock (Sync)
            {
                State = state;
                Error = error ?? "";
                Update(stage);
            }
        }
    }

    public static RecoveryJob? Get(string id)
    {
        if (id.Length != 32 || !id.All(Uri.IsHexDigit)) return null;
        RemoveExpired();
        return Jobs.GetValueOrDefault(id);
    }

    private static void RemoveExpired()
    {
        foreach (var (id, job) in Jobs)
        {
            if (DateTime.UtcNow - job.CreatedUtc <= TimeSpan.FromHours(2) ||
                job.State is "running" or "uploading" or "preparing" ||
                Volatile.Read(ref job.ActiveTransfers) > 0) continue;
            if (Jobs.TryRemove(id, out _))
            {
                try { Directory.Delete(job.Directory, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static RecoveryJob New(string root, string kind)
    {
        RemoveExpired();
        var job = new RecoveryJob
        {
            Directory = Path.Combine(root, "Backups", "component-recovery",
                Guid.NewGuid().ToString("N")),
            Kind = kind
        };
        Directory.CreateDirectory(job.Directory);
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(job.Directory, UnixFileMode.UserRead |
                UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Jobs[job.Id] = job;
        return job;
    }

    private static void ValidateSelection(RecoverySelection value)
    {
        if (!(value.Core || value.ApiConfig || value.Imdb || value.Artwork))
            throw new ArgumentException("Select at least one recovery component.");
        if (!value.Core && (value.MediaCover || value.CustomState))
            throw new ArgumentException("Local artwork/custom state requires Core.");
    }

    private static void ValidateNewCoreBackup(RecoverySelection selection)
    {
        ValidateSelection(selection);
        if (!selection.Core || selection.ApiConfig || selection.Imdb || selection.Artwork)
        {
            throw new ArgumentException(
                "This backup is for Media Vision only. Back up API and MVArtwork separately.");
        }
    }

    /// <summary>
    /// Browser export stores one consistent Core ZIP in the expiring job
    /// directory, then streams an interoperable recovery ZIP to the browser.
    /// Unlike CreateBundle it never stores the second (outer) ZIP on Core.
    /// SQLite still needs enough local room for a temporary snapshot.
    /// </summary>
    public static RecoveryJob StartExport(string appData, IBackupService backup,
        RecoverySelection selection)
    {
        ValidateNewCoreBackup(selection);

        // Even a browser export cannot avoid an on-host consistent SQLite
        // snapshot. Fail visibly if that minimum local staging cannot fit.
        var database = Path.Combine(Path.GetFullPath(appData), "media-vision.db");
        var bytes = File.Exists(database) ? new FileInfo(database).Length : 0;
        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(appData))!)
            .AvailableFreeSpace;
        if (free <= checked(bytes + (256L * 1024 * 1024)))
            throw new IOException(
                "Core requires space for a consistent SQLite snapshot before exporting.");

        if (!Operation.Wait(0))
            throw new InvalidOperationException(
                "Another component recovery operation is running.");

        RecoveryJob job;
        try { job = New(appData, "backup"); }
        catch { Operation.Release(); throw; }
        job.StreamedDownload = true;
        job.SetState("running", "Preparing local Media Vision browser export");
        _ = Task.Run(() =>
        {
            try
            {
                job.Update("Creating consistent Core snapshot for direct browser export");
                var path = backup.BackupPortable(
                    job.Directory, selection.MediaCover, selection.CustomState);
                var entry = new RecoveryEntry("core", "core.zip",
                    new FileInfo(path).Length, Hash(path));
                job.BundlePath = path;
                job.Manifest = new RecoveryManifest(1, "media-vision-recovery",
                    BuildInfo.Version.ToString(), DateTime.UtcNow, selection, [entry]);
                job.SetState("completed",
                    "Media Vision ZIP ready to stream directly to your computer");
            }
            catch (Exception)
            {
                job.SetState("failed", "Direct export could not be prepared",
                    "Core needs temporary space for its SQLite snapshot and compressed files. " +
                    "No final recovery ZIP was stored on the server.");
            }
            finally { Operation.Release(); }
        });
        return job;
    }

    public static async Task StreamCoreDownload(RecoveryJob job,
        Stream destination, CancellationToken ct)
    {
        if (!job.StreamedDownload || job.Kind != "backup" ||
            job.State != "completed" || job.BundlePath is null ||
            job.Manifest?.Entries is not [var entry] ||
            entry.Id != "core" || entry.Name != "core.zip")
            throw new InvalidOperationException("Direct browser export is unavailable.");

        Interlocked.Increment(ref job.ActiveTransfers);
        try
        {
        // BundlePath is produced solely by BackupPortable into the private,
        // random, expiring recovery-job directory. Refuse a path that escapes.
        var root = Path.GetFullPath(job.Directory) + Path.DirectorySeparatorChar;
        var source = Path.GetFullPath(job.BundlePath);
        if (!source.StartsWith(root, StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(source), ".zip",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid temporary export path.");

        if (!File.Exists(source) ||
            new FileInfo(source).Length != entry.Bytes ||
            !string.Equals(Hash(source), entry.Sha256,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Core snapshot changed before download.");

        await using var zip = new ZipArchive(destination, ZipArchiveMode.Create,
            leaveOpen: true);
        var manifest = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
        await using (var writer = new StreamWriter(await manifest.OpenAsync(ct)))
            await writer.WriteAsync(JsonSerializer.Serialize(job.Manifest, Json));

        var core = zip.CreateEntry("core.zip", CompressionLevel.NoCompression);
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read,
            FileShare.Read, 256 * 1024);
        await using var output = await core.OpenAsync(ct);
        await input.CopyToAsync(output, ct);
        }
        finally
        {
            Interlocked.Decrement(ref job.ActiveTransfers);
        }
    }

    public static RecoveryJob StartBackup(string appData, IBackupService backup,
        RecoverySelection selection)
    {
        ValidateNewCoreBackup(selection);
        if (!Operation.Wait(0))
            throw new InvalidOperationException("Another component recovery operation is running.");

        RecoveryJob job;
        try { job = New(appData, "backup"); }
        catch { Operation.Release(); throw; }
        job.SetState("running", "Preparing selected component backup");
        _ = Task.Run(async () =>
        {
            try
            {
                await CreateBundle(job, backup, selection);
                job.SetState("completed", "Verified recovery bundle ready to download");
            }
            catch (Exception ex)
            {
                job.SetState("failed", "Backup failed; no incomplete bundle is downloadable",
                    ex is OperationCanceledException
                        ? "Backup cancelled"
                        : "Unable to back up all selected components. Check connectivity and free disk space.");
            }
            finally { Operation.Release(); }
        });
        return job;
    }

    private static async Task CreateBundle(RecoveryJob job,
        IBackupService backup, RecoverySelection selection)
    {
        // Newly created bundles have exactly one Core-owned component.
        // Separate API/IMDb/MVArtwork backups are managed by those products.
        job.Update("Creating consistent Core database and configuration snapshot");
        var path = backup.BackupPortable(
            job.Directory, selection.MediaCover, selection.CustomState);
        var sources = new List<(string Id, string Path)> { ("core", path) };

        var entries = sources.Select(item => new RecoveryEntry(item.Id,
            item.Id + ".zip", new FileInfo(item.Path).Length, Hash(item.Path))).ToArray();

        var manifest = new RecoveryManifest(1, "media-vision-recovery",
            BuildInfo.Version.ToString(), DateTime.UtcNow, selection, entries);
        var file = Path.Combine(job.Directory, "media-vision-recovery.zip.partial");
        var complete = Path.Combine(job.Directory, "media-vision-recovery.zip");

        job.Update("Packaging selected component archives");
        await using (var target = new FileStream(file, FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 256 * 1024))
        {
            using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
            var entry = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
            await using (var writer = new StreamWriter(entry.Open()))
                await writer.WriteAsync(JsonSerializer.Serialize(manifest, Json));
            var total = entries.Sum(e => e.Bytes);
            long done = 0;
            foreach (var source in sources)
            {
                var dst = zip.CreateEntry(source.Id + ".zip", CompressionLevel.NoCompression);
                await using var input = File.OpenRead(source.Path);
                await using var output = dst.Open();
                var buffer = new byte[256 * 1024];
                int read;
                while ((read = await input.ReadAsync(buffer)) != 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    done += read;
                    job.Update("Packaging " + source.Id + " component", done, total);
                }
            }
        }
        File.Move(file, complete);
        job.BundlePath = complete;
        job.Manifest = manifest;
        foreach (var source in sources.Where(e => e.Path.StartsWith(job.Directory,
                     StringComparison.Ordinal)))
        {
            File.Delete(source.Path);
        }
    }

    public static RecoveryJob PrepareUpload(string appData)
    {
        if (!Operation.Wait(0))
            throw new InvalidOperationException("Another recovery operation is running.");
        try
        {
            var job = New(appData, "restore");
            job.SetState("awaiting-upload", "Select a recovery bundle to upload");
            Operation.Release();
            return job;
        }
        catch { Operation.Release(); throw; }
    }

    public static async Task Upload(RecoveryJob job, Stream body, long bytes,
        CancellationToken ct)
    {
        if (bytes < 100 || bytes > MaximumBundle)
            throw new ArgumentException("Recovery archive size is unsupported.");
        if (!Operation.Wait(0))
            throw new InvalidOperationException("Another recovery operation is running.");

        try
        {
            if (job.State != "awaiting-upload")
                throw new InvalidOperationException("Recovery upload already started.");

            job.SetState("uploading", "Uploading recovery bundle");
            var path = Path.Combine(job.Directory, "uploaded.zip");
            long count = 0;
            await using (var output = new FileStream(path, FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 256 * 1024))
            {
                var buffer = new byte[256 * 1024];
                int read;
                while ((read = await body.ReadAsync(buffer.AsMemory(), ct)) != 0)
                {
                    if (count + read > bytes)
                        throw new InvalidDataException("Recovery upload length mismatch.");
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    count += read;
                    job.Update("Uploading recovery bundle", count, bytes);
                }
            }

            if (count != bytes)
                throw new InvalidDataException("Incomplete recovery archive upload.");
            job.Update("Inspecting and verifying every component checksum");
            job.Manifest = await ValidateAndExtract(job, path, ct);
            job.BundlePath = path;
            job.SetState("ready", "Recovery bundle verified; choose components to restore");
        }
        catch
        {
            job.SetState("failed", "Recovery upload/validation failed",
                "Archive did not pass identity, size or checksum verification.");
            throw;
        }
        finally { Operation.Release(); }
    }

    private static async Task<RecoveryManifest> ValidateAndExtract(
        RecoveryJob job, string path, CancellationToken ct)
    {
        using var zip = ZipFile.OpenRead(path);
        if (zip.Entries.Count is < 2 or > 4 ||
            zip.Entries.Any(e => e.Name != e.FullName) ||
            zip.Entries.Any(e => e.Name.Length == 0))
            throw new InvalidDataException("Invalid recovery bundle entry list.");
        var meta = zip.GetEntry("manifest.json") ??
            throw new InvalidDataException("Missing recovery manifest.");
        if (meta.Length > 16384) throw new InvalidDataException("Oversized recovery manifest.");
        RecoveryManifest manifest;
        await using (var m = meta.Open())
            manifest = (await JsonSerializer.DeserializeAsync<RecoveryManifest>(m, Json, ct)) ??
                throw new InvalidDataException("Invalid manifest.");
        if (manifest.SchemaVersion != 1 ||
            manifest.Product != "media-vision-recovery" ||
            manifest.Entries.Length is < 1 or > 3 ||
            manifest.Selection is null)
            throw new InvalidDataException("Unsupported recovery bundle schema.");

        ValidateSelection(manifest.Selection);
        if (string.IsNullOrWhiteSpace(manifest.CoreVersion) ||
            manifest.CoreVersion.Length > 48)
            throw new InvalidDataException("Recovery version is invalid.");
        var expected = new HashSet<string>(StringComparer.Ordinal);
        if (manifest.Selection.Core) expected.Add("core");
        if (manifest.Selection.ApiConfig || manifest.Selection.Imdb)
            expected.Add("api");
        if (manifest.Selection.Artwork) expected.Add("artwork");
        if (!expected.SetEquals(manifest.Entries.Select(entry => entry.Id)))
            throw new InvalidDataException("Recovery selection and member archives disagree.");

        var names = new HashSet<string>(StringComparer.Ordinal);
        long total = 0;
        foreach (var e in manifest.Entries)
        {
            if ((e.Id, e.Name) is not (("core", "core.zip") or
                ("api", "api.zip") or ("artwork", "artwork.zip")) ||
                !names.Add(e.Id) || e.Bytes is < 100 or > MaximumBundle ||
                e.Sha256.Length != 64 ||
                e.Sha256.Any(c => !Uri.IsHexDigit(c)) ||
                zip.GetEntry(e.Name)?.Length != e.Bytes)
                throw new InvalidDataException("Invalid component name or size.");
            total = checked(total + e.Bytes);
        }
        if (total > MaximumBundle || zip.Entries.Count != manifest.Entries.Length + 1)
            throw new InvalidDataException("Unexpected component archive entry.");

        long completed = 0;
        foreach (var e in manifest.Entries)
        {
            var to = Path.Combine(job.Directory, e.Name);
            await using var input = zip.GetEntry(e.Name)!.Open();
            await using var output = new FileStream(to, FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 256 * 1024);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[256 * 1024];
            long received = 0;
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
            {
                if (received + read > e.Bytes)
                    throw new InvalidDataException("Component expanded past manifest limit.");
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
                sha.AppendData(buffer, 0, read);
                received += read;
                completed += read;
                job.Update("Verifying " + e.Id + " component bytes", completed, total);
            }
            if (received != e.Bytes ||
                !Convert.ToHexString(sha.GetHashAndReset()).Equals(
                    e.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Recovery component checksum mismatch.");
        }

        return manifest;
    }

    public static RecoveryJob StartRestore(RecoveryJob job, IBackupService backup,
        IConfigService config, RecoverySelection selection, string appDataPath)
    {
        ValidateSelection(selection);
        if (job.Kind != "restore" || job.State != "ready" || job.Manifest is null)
            throw new InvalidOperationException("No verified recovery upload is ready.");
        var original = job.Manifest.Selection;
        if (selection.Core && !original.Core ||
            selection.MediaCover && !original.MediaCover ||
            selection.CustomState && !original.CustomState ||
            selection.ApiConfig && !original.ApiConfig ||
            selection.Imdb && !original.Imdb ||
            selection.Artwork && !original.Artwork)
            throw new ArgumentException("Requested component absent from verified recovery bundle.");

        if (!Operation.Wait(0))
            throw new InvalidOperationException("Another recovery operation is running.");
        job.SetState("running", "Checking independent component restore availability");

        _ = Task.Run(async () =>
        {
            try
            {
                if (selection.ApiConfig || selection.Imdb || selection.Artwork)
                {
                    // All connected products must be reachable before ANY
                    // local Core restoration is attempted. Never skip silently.
                    using var api = await MvApiComponentTransport.Connect(
                        config.MvApiAdminUrl, CancellationToken.None);
                    if (selection.ApiConfig || selection.Imdb)
                    {
                        if (selection.Imdb)
                        {
                            job.Update("Stopping independent IMDb serving for safe database restore");
                            await api.StopImdb(CancellationToken.None);
                        }
                        job.Update("Restoring selected independent MV API components");
                        await api.Upload("api", selection.ApiConfig, selection.Imdb,
                            Path.Combine(job.Directory, "api.zip"), job.Update,
                            CancellationToken.None);
                        job.RestartApiRequired = true;
                    }
                    if (selection.Artwork)
                    {
                        job.Update("Safely merging independent MVArtwork backup");
                        await api.Upload("artwork", false, false,
                            Path.Combine(job.Directory, "artwork.zip"), job.Update,
                            CancellationToken.None);
                    }
                }
                if (selection.Core)
                {
                    // When recovery is targeting a *new* independent API host,
                    // retain the explicitly connected destination WebUI URL.
                    // Replacing Core config.xml must not accidentally switch
                    // the new installation back to the old source API host.
                    // Preserve the fresh installation's explicitly configured
                    // independent API destination for every Core restore.
                    // Core-only archives no longer select API components, but
                    // must not replace a new API host with the old source URL.
                    var destinationApiUrl = config.MvApiAdminUrl;
                    job.Update("Restoring Core database and application data");
                    backup.Restore(Path.Combine(job.Directory, "core.zip"),
                        selection.MediaCover, selection.CustomState);
                    job.RestartCoreRequired = true;
                    if (!string.IsNullOrWhiteSpace(destinationApiUrl))
                    {
                        job.Update("Retaining connected destination MV API WebUI");
                        PreserveConnectedApiDestination(appDataPath, destinationApiUrl);
                    }
                }
                job.SetState("completed", "Selected component restore verified; follow restart instructions");
            }
            catch
            {
                job.SetState("failed", "Restore halted; review component connection and logs",
                    "A selected component failed validation or restore. Other already restored components may require a restart.");
            }
            finally { Operation.Release(); }
        });

        return job;
    }

    private static void PreserveConnectedApiDestination(
        string appDataPath, string destinationAdminUrl)
    {
        var file = Path.Combine(Path.GetFullPath(appDataPath), "config.xml");
        if (!File.Exists(file))
            throw new InvalidDataException("Restored Core configuration is missing.");
        var settings = new global::System.Xml.XmlReaderSettings
        {
            DtdProcessing = global::System.Xml.DtdProcessing.Prohibit,
            XmlResolver = null
        };
        global::System.Xml.Linq.XDocument document;
        using (var reader = global::System.Xml.XmlReader.Create(file, settings))
            document = global::System.Xml.Linq.XDocument.Load(reader,
                global::System.Xml.Linq.LoadOptions.PreserveWhitespace);
        if (document.Root?.Name.LocalName != "Config" ||
            document.Root.Name.NamespaceName.Length != 0)
            throw new InvalidDataException("Invalid restored Core configuration.");

        var element = document.Root.Element("MvApiAdminUrl");
        if (element is null)
            document.Root.Add(new global::System.Xml.Linq.XElement("MvApiAdminUrl", destinationAdminUrl));
        else
            element.Value = destinationAdminUrl;

        var temp = file + ".api-destination-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
                document.Save(output);
            if (OperatingSystem.IsLinux())
                File.SetUnixFileMode(temp, File.GetUnixFileMode(file));
            File.Move(temp, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }

        // The independent API destination is an application Config row in
        // SQLite, not solely a config.xml element. Core restore stages its
        // database for the next startup. Patch that verified staging copy so
        // the fresh installation does not reconnect to the old API host.
        var stagedDb = Path.Combine(Path.GetFullPath(appDataPath), "media-vision.restore");
        if (File.Exists(stagedDb))
        {
            var builder = new SQLiteConnectionStringBuilder
            {
                DataSource = stagedDb,
                ReadOnly = false,
                FailIfMissing = true,
                Pooling = false
            };
            using var sqlite = new SQLiteConnection(builder.ConnectionString);
            sqlite.Open();
            using var transaction = sqlite.BeginTransaction();
            using var query = sqlite.CreateCommand();
            query.Transaction = transaction;
            query.CommandText = "UPDATE \"Config\" SET \"Value\" = @url " +
                "WHERE lower(\"Key\") = 'mvapiadminurl'";
            query.Parameters.AddWithValue("@url", destinationAdminUrl);
            if (query.ExecuteNonQuery() == 0)
            {
                query.CommandText = "INSERT INTO \"Config\" (\"Key\", \"Value\") " +
                    "VALUES ('mvapiadminurl', @url)";
                query.ExecuteNonQuery();
            }
            transaction.Commit();
        }
    }

    private static string Hash(string filename)
    {
        using var file = File.OpenRead(filename);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }
}
