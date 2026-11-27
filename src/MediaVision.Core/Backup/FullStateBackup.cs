#pragma warning disable SA1503, SA1117
#pragma warning disable SA1503, SA1513, SA1515, SA1519
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MediaVision.Core.Backup
{
    // The ordinary Media Vision database/config backup now also retains the
    // persistent local state needed to reproduce the same UI after reinstall.
    // Backups, PID files, live SQLite journal files and update staging are
    // never recursively embedded. All source paths are checked for symlinks.
    internal static class FullStateBackup
    {
        private const long MaximumExtraBytes = 12L * 1024 * 1024 * 1024;
        private const int MaximumExtraFiles = 150000;
        private static readonly HashSet<string> ExcludedRootFiles = new(StringComparer.OrdinalIgnoreCase)
        {
            "media-vision.db", "config.xml", "media-vision.pid",
            "media-vision.db-wal", "media-vision.db-shm", "media-vision.db-journal",
            "logs.db-wal", "logs.db-shm", "logs.db-journal"
        };
        private static readonly HashSet<string> ExcludedRootFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "Backups", "backup", ".restore-state", "MediaVisionBackups",
            "media-vision_backup", "media-vision_backup_restore",
            "logs", "temp", "tmp"
        };

        internal static bool AllowedRelativePath(string name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith('/') ||
                name.Contains('\\') || name.Contains(':') ||
                name.Any(char.IsControl)) return false;

            var segments = name.Split('/');
            if (segments.Length == 0 || segments.Any(segment =>
                string.IsNullOrWhiteSpace(segment) || segment is "." or ".."))
                return false;

            if (segments.Length == 1)
                return !ExcludedRootFiles.Contains(segments[0]) &&
                    !ExcludedRootFolders.Contains(segments[0]) &&
                    !segments[0].StartsWith(".", StringComparison.Ordinal);

            return !ExcludedRootFolders.Contains(segments[0]) &&
                !segments[0].StartsWith(".", StringComparison.Ordinal);
        }

        private static void AssertRegularFile(string root, string file)
        {
            var relative = Path.GetRelativePath(root, file);
            if (!AllowedRelativePath(relative.Replace(Path.DirectorySeparatorChar, '/')))
                throw new InvalidDataException("Backup contains an unsafe appdata path.");

            var current = new DirectoryInfo(root);
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Symlinked appdata folder is not supported.");
            var parts = relative.Split(Path.DirectorySeparatorChar);
            for (var i = 0; i < parts.Length - 1; i++)
            {
                current = new DirectoryInfo(Path.Combine(current.FullName, parts[i]));
                if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Symlinked appdata folder is not supported.");
            }
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Symlinked appdata file is not supported.");
        }

        internal static void Append(string archivePath, string appDataPath,
            bool includeMediaCover = true, bool includeCustomState = true,
            Action<string, long, long> onProgress = null)
        {
            var root = Path.GetFullPath(appDataPath);
            var files = new List<(string Path, string Name)>();
            long total = 0;

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');
                if (!AllowedRelativePath(relative) ||
                    relative.Equals("logs.db", StringComparison.OrdinalIgnoreCase))
                    continue;
                var cover = relative.Equals("MediaCover", StringComparison.OrdinalIgnoreCase) ||
                    relative.StartsWith("MediaCover/", StringComparison.OrdinalIgnoreCase);
                if ((cover && !includeMediaCover) || (!cover && !includeCustomState))
                    continue;
                AssertRegularFile(root, file);
                var length = new FileInfo(file).Length;
                if (length < 0 || length > MaximumExtraBytes - total ||
                    files.Count >= MaximumExtraFiles)
                    throw new InvalidDataException("Persistent state exceeds safe backup limits.");
                total += length;
                files.Add((file, "AppData/" + relative));
            }

            // Diagnostics and log databases are intentionally excluded.
            // Only persistent settings, artwork and custom application data
            // belong in a reproducible, minimally scoped full-state backup.
            using var zip = ZipFile.Open(archivePath, ZipArchiveMode.Update);
            long completed = 0;
            foreach (var item in files)
            {
                var relative = item.Name.Substring("AppData/".Length);
                var cover = relative.StartsWith("MediaCover/", StringComparison.OrdinalIgnoreCase);
                var category = cover ? "MediaCover" : "Persistent custom data";
                var entry = zip.CreateEntry(item.Name, CompressionLevel.Optimal);
                using var input = new FileStream(item.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var output = entry.Open();
                var buffer = new byte[256 * 1024];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    output.Write(buffer, 0, read);
                    completed += read;
                    onProgress?.Invoke(category, completed, total);
                }
            }
            onProgress?.Invoke("Persistent data complete", total, total);
        }

        internal static bool IsAllowedArchiveEntry(string name)
        {
            if (name.Equals("INFO", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("config.xml", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("media-vision.db", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("sonarr.db", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("nzbdrone.db", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return name.StartsWith("AppData/", StringComparison.Ordinal) &&
                   AllowedRelativePath(name.Substring("AppData/".Length));
        }

        internal static bool HasFullState(string extracted)
        {
            return Directory.Exists(Path.Combine(extracted, "AppData"));
        }

        // Stage the extracted files on the destination filesystem before any
        // mutation. PrivateTmp and separate /tmp mountpoints often make a
        // direct Directory.Move from the extractor an EXDEV failure.
        private static void CopyPreparedDirectory(string source, string destination,
            Action<long> onCopied = null)
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException("Symlinked restore folders are not allowed.");
            }

            Directory.CreateDirectory(destination);
            foreach (var file in Directory.EnumerateFiles(source))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException("Symlinked restore files are not allowed.");
                }

                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
                onCopied?.Invoke(new FileInfo(file).Length);
            }

            foreach (var directory in Directory.EnumerateDirectories(source))
            {
                CopyPreparedDirectory(directory,
                    Path.Combine(destination, Path.GetFileName(directory)), onCopied);
            }
        }

        // Restore whole owned directories instead of merging stale cached
        // covers. Swaps happen only after every file has been copied locally.
        // Prior state is moved aside and restored if an individual swap fails.
        internal static void RestoreExtras(string extracted, string appData,
            bool includeMediaCover = true, bool includeCustomState = true,
            Action<string, long, long> onProgress = null)
        {
            var from = Path.Combine(extracted, "AppData");
            if (!Directory.Exists(from))
            {
                return; // Historical three-file ZIP
            }

            var destinationRoot = Path.GetFullPath(appData);
            if (!Directory.Exists(destinationRoot) ||
                (File.GetAttributes(destinationRoot) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException("Target appdata path is not a real directory.");
            }

            var transaction = Path.Combine(destinationRoot,
                ".mv-restore-stage-" + Guid.NewGuid().ToString("N"));
            var staged = Path.Combine(transaction, "prepared");
            var recovery = Path.Combine(transaction, "previous");
            var entries = new List<(string Name, bool IsDirectory)>();
            var replaced = new List<(string Target, string Previous)>();
            var committed = false;
            long completedBytes = 0;
            long totalBytes = 0;
            foreach (var rootEntry in Directory.EnumerateFileSystemEntries(from))
            {
                var rootName = Path.GetFileName(rootEntry);
                var coverEntry = rootName.Equals("MediaCover", StringComparison.OrdinalIgnoreCase);
                if ((coverEntry && !includeMediaCover) || (!coverEntry && !includeCustomState))
                    continue;
                var files = Directory.Exists(rootEntry)
                    ? Directory.EnumerateFiles(rootEntry, "*", SearchOption.AllDirectories)
                    : new[] { rootEntry };
                foreach (var file in files)
                    totalBytes = checked(totalBytes + new FileInfo(file).Length);
            }

            Directory.CreateDirectory(staged);
            Directory.CreateDirectory(recovery);
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(from))
                {
                    var name = Path.GetFileName(entry);
                    var cover = name.Equals("MediaCover", StringComparison.OrdinalIgnoreCase);
                    if ((cover && !includeMediaCover) || (!cover && !includeCustomState))
                        continue;
                    if (!AllowedRelativePath(name) ||
                        (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidDataException("Unsafe restored appdata file.");
                    }

                    var directory = Directory.Exists(entry);
                    var prepared = Path.Combine(staged, name);
                    var category = cover ? "Restoring MediaCover artwork" :
                        "Restoring persistent custom data";
                    if (directory)
                    {
                        CopyPreparedDirectory(entry, prepared, size =>
                        {
                            completedBytes += size;
                            onProgress?.Invoke(category, completedBytes, totalBytes);
                        });
                    }
                    else
                    {
                        File.Copy(entry, prepared);
                        completedBytes += new FileInfo(entry).Length;
                        onProgress?.Invoke(category, completedBytes, totalBytes);
                    }

                    entries.Add((name, directory));
                }

                foreach (var entry in entries)
                {
                    var target = Path.Combine(destinationRoot, entry.Name);
                    var previous = Path.Combine(recovery, entry.Name);
                    if (Directory.Exists(target))
                    {
                        Directory.Move(target, previous);
                    }
                    else if (File.Exists(target))
                    {
                        File.Move(target, previous);
                    }

                    replaced.Add((target, previous));
                    var prepared = Path.Combine(staged, entry.Name);
                    if (entry.IsDirectory)
                    {
                        Directory.Move(prepared, target);
                    }
                    else
                    {
                        File.Move(prepared, target);
                    }
                }

                committed = true;
            }
            catch
            {
                // Undo every completed or partially completed rename.
                foreach (var change in Enumerable.Reverse(replaced))
                {
                    if (Directory.Exists(change.Target))
                    {
                        Directory.Delete(change.Target, true);
                    }
                    else if (File.Exists(change.Target))
                    {
                        File.Delete(change.Target);
                    }

                    if (Directory.Exists(change.Previous))
                    {
                        Directory.Move(change.Previous, change.Target);
                    }
                    else if (File.Exists(change.Previous))
                    {
                        File.Move(change.Previous, change.Target);
                    }
                }

                throw;
            }
            finally
            {
                if (committed)
                {
                    // Cleanup problems must not turn a committed restore into
                    // a reported failure or attempt to roll it back later.
                    try
                    {
                        Directory.Delete(transaction, true);
                    }
                    catch (IOException)
                    {
                        // The previous snapshot remains recoverable locally.
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // The previous snapshot remains recoverable locally.
                    }
                }
                // On a failed restore, leave the transaction directory in
                // appdata so any state that could not be rolled back remains
                // available to the operator rather than being deleted.
            }
        }
    }
}
