using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaVision.Core.RootFolders
{
    /// <summary>
    /// Series-only, read-only evidence from immediate child DIRECTORY NAMES.
    /// A year is never inferred from search results, files, or another manager.
    /// </summary>
    public class SeriesSeasonDirectoryEvidence
    {
        private static readonly Regex SeasonDirectoryPattern = new Regex(
            @"^(?:(?<title>.+?)[\s._-]+)?(?:(?:season|series)[\s._-]*|s)(?<number>\d{1,2})(?:\s*(?:[-._]\s*)?(?:\(\s*(?:complete|\d{4})\s*\)|\[\s*(?:complete|\d{4})\s*\]|complete))?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Balanced (YYYY), [YYYY], or a separated bare YYYY suffix only.
        // Malformed brackets cannot supply identity evidence.
        private static readonly Regex YearSuffix = new Regex(
            @"(?:[\s._-]+(?<year>(?:18|19|20)\d{2})|[\s._-]*\((?<year>(?:18|19|20)\d{2})\)|[\s._-]*\[(?<year>(?:18|19|20)\d{2})\])\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex NonTitleCharacters = new Regex(
            @"[^\p{L}\p{N}]+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public List<int> SeasonNumbers { get; set; } = new List<int>();
        public int? SeasonFolderYear { get; set; }
        public int SeasonFolderYearLabelCount { get; set; }
        public int SeasonFolderEpisodeLabelCount { get; set; }
        public bool SeasonFolderYearConflict { get; set; }
        public bool SeasonFolderTitleConflict { get; set; }

        // Unverified alternate titles observed in immediate child season
        // DIRECTORY names. Read-only UI hints, never official aliases or
        // identity evidence. The bounded list is deliberately not complete.
        public List<string> SeasonFolderTitleHints { get; set; } = new List<string>();

        // Unlike display hints, this is an all-or-nothing bounded inventory
        // of every recognised positive-season title label, including those
        // agreeing with the parent. No proof may use a truncated inventory.
        public List<string> SeasonFolderIdentityLabels { get; set; } = new List<string>();
        public int SeasonFolderIdentityDatedSeasonCount { get; set; }

        private static string TitleKey(string name)
        {
            var baseName = YearSuffix.Replace(name ?? string.Empty, string.Empty);
            var deaccented = baseName.Normalize(NormalizationForm.FormD);
            var withoutMarks = Regex.Replace(deaccented, @"[\u0300-\u036f]", string.Empty);
            return NonTitleCharacters.Replace(withoutMarks.Replace("&", "and"), string.Empty)
                .ToLowerInvariant();
        }

        private static readonly Regex EpisodeLabelPattern = new Regex(
            @"^(?<title>.+?)[\s._-]+S(?<season>\d{1,2})E(?<episode>\d{1,3})(?=$|[\s._-])",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mkv", ".mp4", ".avi", ".m4v", ".ts", ".mov", ".wmv", ".mpg", ".mpeg", ".webm"
        };

        // A single dated season directory can be supported by multiple
        // distinct, consistently named video files. Read filenames only,
        // not media contents; conflicting recognized labels invalidate
        // the positive evidence rather than supplying a new title/year.
        public static int CountMatchingEpisodeLabels(
            string parentName, string seasonDirectory, IEnumerable<string> fileNames, int expectedYear)
        {
            var seasonMatch = SeasonDirectoryPattern.Match(seasonDirectory ?? string.Empty);
            var title = seasonMatch.Groups["title"].Value;
            var yearMatch = YearSuffix.Match(title);
            var parentKey = TitleKey(parentName);
            if (!seasonMatch.Success || parentKey.Length == 0 || TitleKey(title) != parentKey ||
                !yearMatch.Success || !int.TryParse(yearMatch.Groups["year"].Value, out var year) ||
                year != expectedYear || !int.TryParse(seasonMatch.Groups["number"].Value, out var season) ||
                season is < 1 or > 99)
            {
                return 0;
            }

            const int maxFiles = 512;
            var files = (fileNames ?? Enumerable.Empty<string>()).Take(maxFiles + 1).ToList();
            if (files.Count > maxFiles)
            {
                return 0;
            }

            var episodes = new HashSet<int>();
            foreach (var file in files.Where(file => VideoExtensions.Contains(Path.GetExtension(file))))
            {
                var match = EpisodeLabelPattern.Match(Path.GetFileNameWithoutExtension(file));
                if (!match.Success)
                {
                    continue;
                }

                var fileTitle = match.Groups["title"].Value;
                var fileYear = YearSuffix.Match(fileTitle);
                if (TitleKey(fileTitle) != parentKey ||
                    (fileYear.Success && int.Parse(fileYear.Groups["year"].Value, CultureInfo.InvariantCulture) != expectedYear) ||
                    int.Parse(match.Groups["season"].Value, CultureInfo.InvariantCulture) != season)
                {
                    return 0;
                }

                var episode = int.Parse(match.Groups["episode"].Value, CultureInfo.InvariantCulture);
                if (episode > 0)
                {
                    episodes.Add(episode);
                }
            }

            return episodes.Count;
        }

        /// <summary>
        /// Examine only the names returned by the caller's bounded single-level
        /// directory listing. Unrecognised extras are not negative evidence.
        /// Recognised prefixed labels naming another Series veto year inference.
        /// </summary>
        public static SeriesSeasonDirectoryEvidence FromNames(string parentName, IEnumerable<string> names)
        {
            var result = new SeriesSeasonDirectoryEvidence();
            var parent = TitleKey(parentName);
            var years = new HashSet<int>();
            var numbers = new HashSet<int>();
            var datedSeasonNumbers = new HashSet<int>();
            var observedDifferentTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var identityLabels = new HashSet<string>(StringComparer.Ordinal);
            var identityDatedSeasons = new HashSet<int>();
            var identityLabelsSafe = true;

            foreach (var name in names ?? Enumerable.Empty<string>())
            {
                var match = SeasonDirectoryPattern.Match(name ?? string.Empty);
                if (!match.Success)
                {
                    continue;
                }

                var title = match.Groups["title"].Success
                    ? match.Groups["title"].Value : null;

                var number = int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture);
                if (number <= 0 || number > 99)
                {
                    continue;
                }

                // Preserve a physical season-number observation even if its
                // prefixed title disagrees with the parent folder. The
                // mismatch remains an explicit hard veto for automatic Series
                // matching: these numbers are diagnostic, not identity proof.
                numbers.Add(number);

                if (title != null)
                {
                    var label = title.Trim();
                    if (label.Length == 0 || label.Length > 120 || label.Any(char.IsControl))
                    {
                        identityLabelsSafe = false;
                    }
                    else
                    {
                        identityLabels.Add(label);
                        if (YearSuffix.IsMatch(label))
                        {
                            identityDatedSeasons.Add(number);
                        }
                    }
                }

                if (title != null && (parent.Length == 0 || TitleKey(title) != parent))
                {
                    result.SeasonFolderTitleConflict = true;

                    // Directory labels are untrusted, including odd control
                    // characters and oversized path components. Preserve a
                    // bounded display/search hint; never turn it into a year
                    // or an automatic identity.
                    var observedTitle = new string(title.Trim().Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
                    if (observedTitle.Length > 0 && observedTitle.Length <= 120)
                    {
                        observedDifferentTitles.Add(observedTitle);
                    }

                    continue;
                }

                if (title == null)
                {
                    // A plain "Season 02" says nothing about the production year.
                    continue;
                }

                var labelled = YearSuffix.Match(title);
                if (!labelled.Success || !labelled.Groups["year"].Success)
                {
                    continue;
                }

                var year = int.Parse(labelled.Groups["year"].Value, CultureInfo.InvariantCulture);
                if (year <= DateTime.UtcNow.Year + 2)
                {
                    years.Add(year);
                    datedSeasonNumbers.Add(number);
                }
            }

            if (identityLabelsSafe && identityLabels.Count is >= 1 and <= 5)
            {
                result.SeasonFolderIdentityLabels = identityLabels.OrderBy(value => value, StringComparer.Ordinal).ToList();
                result.SeasonFolderIdentityDatedSeasonCount = identityDatedSeasons.Count;
            }

            result.SeasonNumbers = numbers.OrderBy(value => value).ToList();
            result.SeasonFolderTitleHints = observedDifferentTitles
                .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                .ThenBy(value => value, StringComparer.Ordinal)
                .Take(5)
                .ToList();
            result.SeasonFolderYearConflict = years.Count > 1;
            result.SeasonFolderYear = years.Count == 1 && !result.SeasonFolderTitleConflict
                ? years.Single() : (int?)null;

            // A single possibly mislabeled directory cannot certify the
            // premiere year on an otherwise yearless parent during a
            // truncated TVDb search. Count DIFFERENT season numbers only.
            result.SeasonFolderYearLabelCount = result.SeasonFolderYear.HasValue
                ? datedSeasonNumbers.Count : 0;
            return result;
        }
    }
}
