#pragma warning disable SA1503, SA1513, SA1515, SA1519, SA1117, SA1107, SA1502, CA5389
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace MediaVision.Core.Backup
{
    // Raw component sizes remain exact. ZIP sizes are bounded, read-only,
    // sampled DEFLATE estimates; never create backup files to calculate them.
    public static class BackupComponentInventory
    {
        private const int SampleCount = 16;
        private const int WindowBytes = 1024 * 1024;
        private const long SampleBudget = (long)SampleCount * WindowBytes;

        public sealed record Component(string Id, string Label, long Bytes, long Files,
            bool Required, bool DefaultSelected, long? CompressedBytes);

        private sealed record SampleFile(string Path, long Bytes);

        public static object Scan(string appData, string configuration)
        {
            var root = Path.GetFullPath(appData);
            long mediaBytes = 0, customBytes = 0, mediaFiles = 0, customFiles = 0;
            var mediaSources = new List<SampleFile>();
            var customSources = new List<SampleFile>();
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, path).Replace(
                    Path.DirectorySeparatorChar, '/');
                if (!FullStateBackup.AllowedRelativePath(relative) ||
                    relative.Equals("logs.db", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Consistent with actual backup packaging: never traverse a
                // symbolic file instead of backing up the requested appdata.
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Persistent appdata contains a symbolic link.");

                var bytes = new FileInfo(path).Length;
                var cover = relative.StartsWith("MediaCover/", StringComparison.OrdinalIgnoreCase);
                if (cover)
                {
                    mediaBytes = checked(mediaBytes + bytes);
                    mediaFiles++;
                    if (bytes > 0) mediaSources.Add(new SampleFile(path, bytes));
                }
                else
                {
                    customBytes = checked(customBytes + bytes);
                    customFiles++;
                    if (bytes > 0) customSources.Add(new SampleFile(path, bytes));
                }
            }

            var db = Path.Combine(root, "media-vision.db");
            var dbBytes = File.Exists(db) ? new FileInfo(db).Length : 0;
            var configBytes = File.Exists(configuration) ?
                new FileInfo(configuration).Length : 0;
            var dbCompressed = EstimateFile(db, dbBytes);
            var configCompressed = EstimateFile(configuration, configBytes);
            long? coreCompressed = dbCompressed.HasValue && configCompressed.HasValue
                ? checked(dbCompressed.Value + configCompressed.Value)
                : null;
            var disk = new DriveInfo(Path.GetPathRoot(root)!);
            return new
            {
                components = new object[]
                {
                    new Component("core", "Core database and configuration",
                        dbBytes + configBytes, 2, true, true, coreCompressed),
                    new Component("mediaCover", "MediaCover artwork",
                        mediaBytes, mediaFiles, false, true,
                        EstimateCollection(mediaSources, mediaBytes)),
                    new Component("custom", "Persistent custom data",
                        customBytes, customFiles, false, true,
                        EstimateCollection(customSources, customBytes))
                },
                freeBytes = disk.AvailableFreeSpace,
                accuracy = "raw bytes exact; ZIP bytes approximate from bounded read-only DEFLATE samples",
                snapshotUtc = DateTime.UtcNow
            };
        }

        private static long? EstimateFile(string path, long bytes)
        {
            if (bytes == 0) return 0;
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                if (stream.Length != bytes) return null;

                long sampled = 0;
                long compressed = 0;
                if (bytes <= SampleBudget)
                {
                    compressed = CompressWindow(stream, 0, checked((int)bytes));
                    sampled = bytes;
                }
                else
                {
                    for (var index = 0; index < SampleCount; index++)
                    {
                        // Sample the entire DB evenly without reading hundreds
                        // of megabytes on every Backup page refresh.
                        var start = (long)((decimal)(bytes - WindowBytes) *
                            (index + 0.5m) / SampleCount);
                        compressed += CompressWindow(stream, start, WindowBytes);
                        sampled += WindowBytes;
                    }
                }

                return ScaleEstimate(bytes, compressed, sampled);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or OverflowException)
            {
                // The raw size is still useful. Never invent a ZIP size when
                // source files are unreadable or concurrently replaced.
                return null;
            }
        }

        private static long? EstimateCollection(List<SampleFile> files, long bytes)
        {
            if (bytes == 0) return 0;
            if (files.Count == 0) return null;

            try
            {
                long sampled = 0;
                long compressed = 0;
                for (var i = 0; i < SampleCount; i++)
                {
                    var position = (long)((decimal)bytes * (i + 0.5m) / SampleCount);
                    long running = 0;
                    SampleFile target = null;
                    foreach (var file in files)
                    {
                        if (position < running + file.Bytes)
                        {
                            target = file;
                            break;
                        }
                        running += file.Bytes;
                    }

                    target ??= files[^1];
                    var window = (int)Math.Min(WindowBytes, target.Bytes);
                    var center = Math.Clamp(position - running, 0, target.Bytes);
                    var start = Math.Clamp(center - (window / 2), 0, target.Bytes - window);
                    using var stream = new FileStream(target.Path, FileMode.Open,
                        FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (stream.Length != target.Bytes) return null;

                    // ZIP compresses artwork/custom files separately. Each
                    // sample is deliberately compressed as an independent file.
                    compressed += CompressWindow(stream, start, window);
                    sampled += window;
                }

                return ScaleEstimate(bytes, compressed, sampled);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or OverflowException)
            {
                return null;
            }
        }

        private static long ScaleEstimate(long bytes, long compressed, long sampled)
        {
            if (sampled == 0) return 0;
            var projected = (long)Math.Round((decimal)compressed * bytes / sampled);
            return Math.Clamp(projected, 0, bytes);
        }

        private static long CompressWindow(Stream source, long offset, int bytes)
        {
            source.Seek(offset, SeekOrigin.Begin);
            using var result = new MemoryStream();
            using (var compressor = new DeflateStream(result,
                CompressionLevel.Optimal, leaveOpen: true))
            {
                var buffer = new byte[64 * 1024];
                var remaining = bytes;
                while (remaining > 0)
                {
                    var read = source.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                    if (read == 0) throw new EndOfStreamException("Compression sample changed.");
                    compressor.Write(buffer, 0, read);
                    remaining -= read;
                }
            }

            return result.Length;
        }
    }
}
