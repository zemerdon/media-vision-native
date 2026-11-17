#pragma warning disable SA1501, SA1503, SA1513, SA1515, SA1117 // Bounded redaction utility; source safety checks enforced by tests.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MediaVision.Api.V3.System
{
    // Deliberately tiny, bounded export. Raw logs, configuration, databases and
    // catalogue entries are never added to the archive, even as attachments.
    public static class SupportArchiveBuilder
    {
        private const int MaxFilesPerFolder = 3;
        private const int MaxSourceBytesPerFile = 65536;
        private const int MaxLinesPerFile = 250;
        private static readonly Regex Sensitive = new(
            @"(?i)\b(?:apikey|api[_ -]?key|password|passwd|pwd|token|secret|authorization|bearer|cookie|csrf|session|credential|private[_ -]?key|access[_ -]?key|auth[_ -]?header)\b",
            RegexOptions.Compiled);
        private static readonly Regex Url = new(
            @"(?i)\b(?:https?|ftp|smb)://[^\s""']+", RegexOptions.Compiled);
        private static readonly Regex Email = new(
            @"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled);
        private static readonly Regex Paths = new(
            @"(?:[A-Za-z]:\\[^\s""']+|/(?:home|root|srv|mnt|media|storage|var|opt|tmp)/[^\s""']+)",
            RegexOptions.Compiled);
        private static readonly Regex IpAddress = new(
            @"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
        private static readonly Regex HexOrToken = new(
            @"\b[A-Za-z0-9_\-]{32,}\b", RegexOptions.Compiled);
        private static readonly Regex Quoted = new(
            "(?:\"[^\"]{2,}\"|'[^']{2,}')", RegexOptions.Compiled);
        private static readonly Regex NamedEntities = new(
            @"(?i)\b(?:title|series|movie|folder|filename|filepath|path|download|username|user)\s*[=:]\s*\S+",
            RegexOptions.Compiled);

        public static byte[] Build(string logFolder, string updateLogFolder, string version)
        {
            using var output = new MemoryStream();
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                var manifest = new
                {
                    product = "Media Vision Core",
                    version,
                    createdUtc = DateTime.UtcNow.ToString("O"),
                    os = RuntimeInformation.OSDescription,
                    architecture = RuntimeInformation.ProcessArchitecture.ToString(),
                    dotNetRuntime = Environment.Version.ToString(),
                    redaction = "Best-effort automatic scrubbing; inspect before sharing.",
                    consent = "Downloaded locally only. No upload, email or telemetry.",
                    source = "The most recent bounded tails of local Core and updater text logs only."
                };
                Add(zip, "system/summary.json", JsonSerializer.Serialize(manifest,
                    new JsonSerializerOptions { WriteIndented = true }));
                Add(zip, "README.txt",
                    "Media Vision support archive - generated on request only.\n" +
                    "INCLUDED: application version, safe runtime/OS basics and up to three\n" +
                    "recently modified Core log files plus three updater log files, each\n" +
                    "limited to the last 64 KiB and at most 250 redacted lines.\n" +
                    "NOT INCLUDED: original raw logs, configuration, API credentials,\n" +
                    "cookies, databases, library titles/lists, media files, filesystem\n" +
                    "inventory, download history, indexers, tokens or other applications.\n" +
                    "IP addresses, URLs, paths, emails, quoted strings, long identifiers\n" +
                    "and sensitive-looking log entries are aggressively scrubbed.\n" +
                    "Automatic redaction cannot guarantee removal of every possible\n" +
                    "private detail. OPEN AND REVIEW ALL FILES before sharing.\n" +
                    "Nothing is transmitted automatically; contact: media-vision@zemerdon.com\n");
                AddLogs(zip, "core", logFolder);
                AddLogs(zip, "updater", updateLogFolder);
            }
            return output.ToArray();
        }

        private static void AddLogs(ZipArchive zip, string kind, string folder)
        {
            if (!Directory.Exists(folder)) return;
            IEnumerable<FileInfo> files;
            try
            {
                files = new DirectoryInfo(folder).EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly)
                    .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Take(MaxFilesPerFolder).ToList();
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            var index = 0;
            foreach (var file in files)
            {
                try
                {
                    using var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    // Read tail in bounded memory, without touching other directories or
                    // processing whole multi-gigabyte historical logs.
                    input.Seek(Math.Max(0, input.Length - MaxSourceBytesPerFile), SeekOrigin.Begin);
                    using var reader = new StreamReader(input, Encoding.UTF8, true);
                    var text = reader.ReadToEnd();
                    var lines = text.Split('\n');
                    var sanitized = lines.Skip(Math.Max(0, lines.Length - MaxLinesPerFile))
                        .Select(Scrub).Where(line => line.Length != 0);
                    Add(zip, $"logs/{kind}-{++index}.txt", string.Join("\n", sanitized) + "\n");
                }
                catch (IOException) { /* Log rotated while downloading. */ }
                catch (UnauthorizedAccessException) { /* Do not expose file paths. */ }
            }
        }

        public static string Scrub(string input)
        {
            var line = (input ?? "").TrimEnd('\r', '\n');
            if (line.Length > 1800) line = line[..1800];
            if (Sensitive.IsMatch(line))
                return "[REDACTED: potentially sensitive log entry]";
            line = Url.Replace(line, "[URL]");
            line = Email.Replace(line, "[EMAIL]");
            line = Paths.Replace(line, "[PATH]");
            line = IpAddress.Replace(line, "[IP]");
            line = NamedEntities.Replace(line, "[PRIVATE VALUE]");
            line = Quoted.Replace(line, "[QUOTED VALUE]");
            line = HexOrToken.Replace(line, "[IDENTIFIER]");
            return line.Length > 600 ? line[..600] + " [TRUNCATED]" : line;
        }

        private static void Add(ZipArchive zip, string path, string content)
        {
            var entry = zip.CreateEntry(path, CompressionLevel.Fastest);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }
    }
}
