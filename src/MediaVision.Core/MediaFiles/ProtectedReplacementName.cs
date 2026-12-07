using System;
using System.IO;
using System.Text.RegularExpressions;
using MediaVision.Common.Disk;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public static class ProtectedReplacementName
    {
        private static readonly Regex StagingSuffix = new(@"\.mediavision-upgrade-[0-9a-f]{32}$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static string FinalPath(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var finalName = StagingSuffix.Replace(name, string.Empty);
            return name == finalName ? path : Path.Combine(Path.GetDirectoryName(path), finalName + Path.GetExtension(path));
        }

        // Only called after a registered replacement has survived old-file
        // cleanup. Never overwrite an unexpected file or discard the staging file.
        public static bool TryFinalize(
            string source,
            long expectedSize,
            IDiskProvider disk,
            Action<string> persist,
            Func<string> readRegisteredPath,
            Logger logger)
        {
            var destination = FinalPath(source);
            if (source == destination)
            {
                return false;
            }

            if (expectedSize <= 0 || !disk.FileExists(source) ||
                disk.GetFileSize(source) != expectedSize || disk.FileExists(destination))
            {
                logger.Warn("Protected media replacement retains its registered staging path; missing source or occupied final name: {0}", source);
                return false;
            }

            try
            {
                disk.MoveFile(source, destination, false);
            }
            catch (Exception ex)
            {
                logger.Warn(ex, "Unable to finalize protected replacement filename: {0}", source);
                return false;
            }

            try
            {
                persist(destination);
                return true;
            }
            catch (Exception ex)
            {
                // A database commit may have succeeded before an exception.
                // Read the authoritative row before compensating the disk move.
                logger.Warn(ex, "Unable to persist final replacement path: {0}", destination);
                var registered = readRegisteredPath();
                if (registered == destination)
                {
                    return true;
                }

                if (registered != source || disk.FileExists(source) ||
                    !disk.FileExists(destination))
                {
                    throw new IOException("Protected replacement needs manual recovery; media retained at " + destination, ex);
                }

                disk.MoveFile(destination, source, false);
                return false;
            }
        }
    }
}
