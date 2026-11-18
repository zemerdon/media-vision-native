#pragma warning disable SA1503, SA1513, SA1515, SA1519, SA1117, SA1107, SA1502, CA5389
using System;
using System.IO;

namespace MediaVision.Core.Backup
{
    // Non-mutating, exact raw byte inventory. Compressed ZIP size is only
    // an estimate: already-compressed JPG/PNG/WebP and SQLite compress differently.
    public static class BackupComponentInventory
    {
        public sealed record Component(string Id, string Label, long Bytes, long Files,
            bool Required, bool DefaultSelected);

        public static object Scan(string appData, string configuration)
        {
            var root = Path.GetFullPath(appData);
            long mediaBytes = 0, customBytes = 0, mediaFiles = 0, customFiles = 0;
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, path).Replace(
                    Path.DirectorySeparatorChar, '/');
                if (!FullStateBackup.AllowedRelativePath(relative) ||
                    relative.Equals("logs.db", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Reject symlinks instead of silently estimating a target
                // that the real backup would refuse to package.
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Persistent appdata contains a symbolic link.");

                var cover = relative.StartsWith("MediaCover/", StringComparison.OrdinalIgnoreCase);
                if (cover)
                {
                    mediaBytes = checked(mediaBytes + new FileInfo(path).Length);
                    mediaFiles++;
                }
                else
                {
                    customBytes = checked(customBytes + new FileInfo(path).Length);
                    customFiles++;
                }
            }

            var db = Path.Combine(root, "media-vision.db");
            var dbBytes = File.Exists(db) ? new FileInfo(db).Length : 0;
            var configBytes = File.Exists(configuration) ?
                new FileInfo(configuration).Length : 0;
            var disk = new DriveInfo(Path.GetPathRoot(root)!);
            return new
            {
                components = new object[]
                {
                    new Component("core", "Core database and configuration",
                        dbBytes + configBytes, 2, true, true),
                    new Component("mediaCover", "MediaCover artwork",
                        mediaBytes, mediaFiles, false, true),
                    new Component("custom", "Persistent custom data",
                        customBytes, customFiles, false, true)
                },
                freeBytes = disk.AvailableFreeSpace,
                accuracy = "raw-bytes; compressed size varies",
                snapshotUtc = DateTime.UtcNow
            };
        }
    }
}
