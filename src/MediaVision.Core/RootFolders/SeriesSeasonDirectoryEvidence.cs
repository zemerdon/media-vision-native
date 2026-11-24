using System;
using System.Collections.Generic;
using System.Globalization;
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
            @"[^a-z0-9]+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public List<int> SeasonNumbers { get; set; } = new List<int>();
        public int? SeasonFolderYear { get; set; }
        public int SeasonFolderYearLabelCount { get; set; }
        public bool SeasonFolderYearConflict { get; set; }
        public bool SeasonFolderTitleConflict { get; set; }

        // Unverified alternate titles observed in immediate child season
        // DIRECTORY names. Read-only UI hints, never official aliases or
        // identity evidence. The bounded list is deliberately not complete.
        public List<string> SeasonFolderTitleHints { get; set; } = new List<string>();

        private static string TitleKey(string name)
        {
            var baseName = YearSuffix.Replace(name ?? string.Empty, string.Empty);
            var deaccented = baseName.Normalize(NormalizationForm.FormD);
            var withoutMarks = Regex.Replace(deaccented, @"[\u0300-\u036f]", string.Empty);
            return NonTitleCharacters.Replace(withoutMarks.Replace("&", "and"), string.Empty)
                .ToLowerInvariant();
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
