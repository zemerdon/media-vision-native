#pragma warning disable SA1503, SA1117, SA1513, SA1515, SA1519
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace MediaVision.Update.UpdateEngine
{
    // Files used to reproduce application presentation/custom state after an
    // updater rollback. Configuration and SQLite are handled by BackupAppData.
    // Volatile files, recursively nested backups and media outside appdata
    // are deliberately never snapshotted or removed.
    internal static class PersistentAppDataSnapshot
    {
        private const long MaximumBytes = 12L * 1024 * 1024 * 1024;
        private const int MaximumFiles = 150000;
        private const string ExtraFolder = "persistent-state";
        private const string ManifestName = "persistent-state-manifest.json";

        private static readonly HashSet<string> OmittedRoots = new(StringComparer.OrdinalIgnoreCase)
        {
            "config.xml", "media-vision.db", "media-vision.pid",
            "media-vision.db-wal", "media-vision.db-shm", "media-vision.db-journal",
            "logs.db", "logs.db-wal", "logs.db-shm", "logs.db-journal",
            "Backups", "backup", "MediaVisionBackups", "media-vision_backup",
            "media-vision_backup_restore", ".restore-state",
            "logs", "UpdateLogs", "temp", "tmp"
        };

        private sealed class SnapshotManifest
        {
            public List<string> Directories { get; set; } = new();
            public Dictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);
        }

        private static bool AllowedRoot(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                   !name.StartsWith(".", StringComparison.Ordinal) &&
                   !OmittedRoots.Contains(name) &&
                   name.IndexOfAny(new[] { '/', '\\', ':' }) < 0;
        }

        private static void AssertRegular(string path)
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Symlinked persistent appdata is not supported.");
        }

        private static IEnumerable<string> EligibleRoots(string root)
        {
            AssertRegular(root);
            return Directory.EnumerateFileSystemEntries(root)
                .Where(path => AllowedRoot(Path.GetFileName(path)))
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }

        private static string HashFile(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }

        private static void CopyTree(string source, string destination,
                                     SnapshotManifest manifest, string relative,
                                     ref long bytes)
        {
            AssertRegular(source);
            if (Directory.Exists(source))
            {
                Directory.CreateDirectory(destination);
                manifest.Directories.Add(relative);
                foreach (var child in Directory.EnumerateFileSystemEntries(source)
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    var name = Path.GetFileName(child);
                    if (name is "." or ".." || string.IsNullOrWhiteSpace(name))
                        throw new InvalidDataException("Invalid persistent appdata entry.");
                    CopyTree(child, Path.Combine(destination, name), manifest,
                        relative + "/" + name, ref bytes);
                }
                return;
            }

            if (!File.Exists(source))
                throw new InvalidDataException("Nonregular persistent appdata entry.");

            var size = new FileInfo(source).Length;
            if (manifest.Files.Count >= MaximumFiles ||
                size < 0 || size > MaximumBytes - bytes)
                throw new InvalidDataException("Persistent appdata snapshot exceeds safe limits.");

            bytes += size;
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination);
            manifest.Files.Add(relative, HashFile(destination));
        }

        private static void ValidatePath(string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) ||
                relative.Contains('\\') || relative.Contains(':') ||
                relative.StartsWith("/", StringComparison.Ordinal) ||
                relative.Split('/').Any(segment =>
                    string.IsNullOrWhiteSpace(segment) || segment is "." or ".." ||
                    segment.Any(char.IsControl)) ||
                !AllowedRoot(relative.Split('/')[0]))
                throw new InvalidDataException("Unsafe persistent snapshot path.");
        }

        public static void Backup(string appData, string backupFolder)
        {
            var snapshot = Path.Combine(backupFolder, ExtraFolder);
            var manifestPath = Path.Combine(backupFolder, ManifestName);
            if (File.Exists(manifestPath) || Directory.Exists(snapshot))
                throw new InvalidDataException("Stale persistent state snapshot must be cleared first.");

            AssertRegular(appData);
            var manifest = new SnapshotManifest();
            long bytes = 0;
            Directory.CreateDirectory(snapshot);
            foreach (var root in EligibleRoots(appData))
                CopyTree(root, Path.Combine(snapshot, Path.GetFileName(root)),
                    manifest, Path.GetFileName(root), ref bytes);

            var json = JsonSerializer.Serialize(manifest);
            File.WriteAllText(manifestPath, json);
        }

        private static SnapshotManifest Verify(string backupFolder)
        {
            var path = Path.Combine(backupFolder, ManifestName);
            if (!File.Exists(path))
                throw new InvalidDataException("Completed persistent-state snapshot manifest is missing.");

            AssertRegular(path);
            var manifest = JsonSerializer.Deserialize<SnapshotManifest>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Persistent state manifest is unreadable.");
            if (manifest.Directories == null || manifest.Files == null ||
                manifest.Files.Count > MaximumFiles || manifest.Directories.Count > MaximumFiles)
                throw new InvalidDataException("Persistent state manifest exceeds limits.");

            var snapshot = Path.Combine(backupFolder, ExtraFolder);
            AssertRegular(snapshot);

            var expected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var directory in manifest.Directories)
            {
                ValidatePath(directory);
                if (!expected.Add(directory) ||
                    !Directory.Exists(Path.Combine(snapshot, directory.Replace('/', Path.DirectorySeparatorChar))))
                    throw new InvalidDataException("Missing or duplicate persistent-state directory.");
            }

            long bytes = 0;
            foreach (var pair in manifest.Files)
            {
                ValidatePath(pair.Key);
                if (!expected.Add(pair.Key))
                    throw new InvalidDataException("Duplicate persistent-state item.");

                var file = Path.Combine(snapshot, pair.Key.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(file))
                    throw new InvalidDataException("Persistent snapshot file is missing.");
                AssertRegular(file);
                var size = new FileInfo(file).Length;
                if (size > MaximumBytes - bytes || size < 0 ||
                    !string.Equals(HashFile(file), pair.Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Persistent snapshot file is corrupt.");
                bytes += size;
            }

            // A manifest must describe every file and directory. Reject any
            // injected extras; do not follow symlinks during validation.
            var discovered = new SnapshotManifest();
            long discoveredBytes = 0;
            foreach (var root in EligibleRoots(snapshot))
                Collect(root, Path.GetFileName(root), discovered, ref discoveredBytes);
            if (!expected.SetEquals(discovered.Directories.Concat(discovered.Files.Keys)))
                throw new InvalidDataException("Unexpected persistent snapshot entries.");

            return manifest;
        }

        private static void Collect(string source, string relative,
                                    SnapshotManifest manifest, ref long bytes)
        {
            AssertRegular(source);
            if (Directory.Exists(source))
            {
                manifest.Directories.Add(relative);
                foreach (var child in Directory.EnumerateFileSystemEntries(source))
                    Collect(child, relative + "/" + Path.GetFileName(child), manifest, ref bytes);
                return;
            }

            var size = new FileInfo(source).Length;
            if (manifest.Files.Count >= MaximumFiles || size > MaximumBytes - bytes)
                throw new InvalidDataException("Persistent snapshot exceeds limits.");
            bytes += size;
            manifest.Files.Add(relative, string.Empty);
        }

        public static void Restore(string appData, string backupFolder)
        {
            var manifest = Verify(backupFolder);
            AssertRegular(appData);
            var snapshot = Path.Combine(backupFolder, ExtraFolder);
            var transaction = Path.Combine(appData, ".mv-updater-rollback-" + Guid.NewGuid().ToString("N"));
            var prepared = Path.Combine(transaction, "prepared");
            var prior = Path.Combine(transaction, "prior");
            var changes = new List<(string Target, string Previous)>();
            var complete = false;

            Directory.CreateDirectory(prepared);
            Directory.CreateDirectory(prior);
            try
            {
                // Stage every file, including empty folders, before touching
                // any existing live persistent state.
                long bytes = 0;
                var staged = new SnapshotManifest();
                foreach (var root in EligibleRoots(snapshot))
                    CopyTree(root, Path.Combine(prepared, Path.GetFileName(root)),
                        staged, Path.GetFileName(root), ref bytes);

                var current = EligibleRoots(appData).ToList();
                long currentBytes = 0;
                var currentManifest = new SnapshotManifest();
                foreach (var root in current)
                    Collect(root, Path.GetFileName(root), currentManifest, ref currentBytes);

                var desiredNames = manifest.Directories.Concat(manifest.Files.Keys)
                    .Select(path => path.Split('/')[0])
                    .Distinct(StringComparer.Ordinal).ToArray();
                var allNames = current.Select(Path.GetFileName).Concat(desiredNames)
                    .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();

                foreach (var name in allNames)
                {
                    var target = Path.Combine(appData, name);
                    var previous = Path.Combine(prior, name);
                    if (Directory.Exists(target))
                        Directory.Move(target, previous);
                    else if (File.Exists(target))
                        File.Move(target, previous);

                    changes.Add((target, previous));
                    var replacement = Path.Combine(prepared, name);
                    if (Directory.Exists(replacement))
                        Directory.Move(replacement, target);
                    else if (File.Exists(replacement))
                        File.Move(replacement, target);
                }

                complete = true;
            }
            catch
            {
                foreach (var change in changes.AsEnumerable().Reverse())
                {
                    if (Directory.Exists(change.Target))
                        Directory.Delete(change.Target, true);
                    else if (File.Exists(change.Target))
                        File.Delete(change.Target);

                    if (Directory.Exists(change.Previous))
                        Directory.Move(change.Previous, change.Target);
                    else if (File.Exists(change.Previous))
                        File.Move(change.Previous, change.Target);
                }
                throw;
            }
            finally
            {
                if (complete)
                {
                    // Cleanup failures must not falsely report restore failure
                    // after a completed, consistent transaction.
                    try
                    {
                        Directory.Delete(transaction, true);
                    }
                    catch (IOException)
                    {
                        // Prior snapshot remains recoverable in local staging.
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Prior snapshot remains recoverable in local staging.
                    }
                }
                // On a failed rollback retain the scratch recovery directory.
            }
        }
    }
}
