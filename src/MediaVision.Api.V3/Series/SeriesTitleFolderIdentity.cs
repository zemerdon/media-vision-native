#pragma warning disable SA1503, SA1519, SA1500
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SeriesModel = MediaVision.Core.Tv.Series;

namespace MediaVision.Api.V3.Series
{
    // Reuse existing Library Import's physical-folder matching input.
    // Folder names are search evidence, not permission to overwrite an
    // existing canonical/primary provider identity or its episode inventory.
    internal static class SeriesTitleFolderIdentity
    {
        private static readonly Regex FolderYear = new(
            @"(?:^|[\s._\[(])((?:18|19|20)\d{2})(?=$|[\s._\])])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex TechnicalTail = new(
            @"^(?:480p|576p|720p|1080p|2160p|4320p|4k|8k|bluray|brrip|web|dl|webdl|webrip|hdtv|hdrip|dvdrip|x264|x265|h264|h265|hevc|av1|hdr|dv|remux|repack|proper|10bit|8bit|aac|dts|atmos|mkv|mp4)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex StopWord = new(
            @"\b(?:of|in|from|since)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        internal static string FolderName(SeriesModel series)
        {
            var path = series?.Path?.Trim().TrimEnd('/', '\\');
            var name = string.IsNullOrWhiteSpace(path) ?
                null : Path.GetFileName(path.Replace('\\', '/'));
            return string.IsNullOrWhiteSpace(name) ?
                series?.Title?.Trim() ?? string.Empty : name.Trim();
        }

        internal static (string Term, int Year) Parse(SeriesModel series)
        {
            var folder = FolderName(series);
            var currentYear = DateTime.UtcNow.Year;
            var candidates = FolderYear.Matches(folder).Cast<Match>().Reverse();
            foreach (var match in candidates)
            {
                if (match.Index <= 0 ||
                    !int.TryParse(match.Groups[1].Value, out var year) ||
                    year > currentYear + 2)
                    continue;

                var suffix = folder.Substring(match.Index + match.Length)
                    .TrimStart(' ', '.', '_', '-', ')', ']');
                var trailing = Regex.Split(suffix, @"[\s._\-\[\]()]+")
                    .Where(token => token.Length > 0);
                if (!trailing.All(token => TechnicalTail.IsMatch(token)))
                    continue;

                var prefix = folder.Substring(0, match.Index).TrimEnd();
                if (match.Value[0] is not ('(' or '[') && StopWord.IsMatch(prefix))
                    continue;

                var term = Regex.Replace(prefix, @"[._]+", " ");
                term = Regex.Replace(term, @"\s+", " ")
                    .TrimEnd(' ', '-', '[', '(').Trim();
                if (!string.IsNullOrWhiteSpace(term))
                    return (term, year);
            }

            var clean = Regex.Replace(folder, @"[._]+", " ");
            clean = Regex.Replace(clean, @"\s+", " ").Trim();
            return (clean, 0);
        }

        internal static bool TitleAgrees(SeriesModel series, string title)
        {
            var folder = Parse(series).Term;
            return !string.IsNullOrWhiteSpace(folder) &&
                   !string.IsNullOrWhiteSpace(title) &&
                   MediaVision.Core.Parser.Parser.CleanSeriesTitle(folder) ==
                   MediaVision.Core.Parser.Parser.CleanSeriesTitle(title);
        }

        internal static bool YearContradicts(SeriesModel series, int candidateYear)
        {
            var year = Parse(series).Year;
            return year > 0 && candidateYear != year;
        }
    }
}
