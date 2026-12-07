using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    // Separate positive-evidence path; a failed proof never changes the
    // existing manual-review decision. No title-specific exceptions.
    public static class SeriesImportDirectoryIdentity
    {
        private static readonly Regex YearSuffix = new Regex(
            @"\s+(?:\((?<year>(?:18|19|20)\d{2})\)|\[(?<year>(?:18|19|20)\d{2})\]|(?<year>(?:18|19|20)\d{2}))$",
            RegexOptions.CultureInvariant);

        private static readonly string[] Types = { "tvSeries", "tvMiniSeries" };

        internal static (string Title, int? Year) Parse(string value)
        {
            var label = value.Trim();
            var match = YearSuffix.Match(label);
            if (!match.Success)
            {
                return (label, null);
            }

            var title = label[..match.Index].Trim();
            if (Regex.IsMatch(title, @"\b(?:of|in|from|since)$", RegexOptions.IgnoreCase) &&
                char.IsDigit(match.Value.Trim()[0]))
            {
                return (label, null);
            }

            return (title, int.Parse(match.Groups["year"].Value));
        }

        private static string Key(string value) =>
            TitleSearchNormalizer.NormalizeQuery(value).ToLowerInvariant();

        private static string RivalKey(string value) =>
            Regex.Replace(Key(value), @"^(?:the|an|a)\s+", string.Empty);

        private static bool ValidLabel(string value) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= 120 && !value.Any(char.IsControl);

        public static List<Series> Verify(
            string parent,
            IReadOnlyCollection<string> labels,
            IReadOnlyCollection<int> seasons,
            int datedSeasonCount,
            SeriesMetadataPreferences prefs,
            ISeriesImdbMetadataLookup imdb,
            ITvdbSeriesSearch tvdb,
            ITvMazeSeriesImdbCrosswalkLookup third)
        {
            var none = new List<Series>();
            if (!prefs.ImdbEnabled || !prefs.TvdbEnabled ||
                prefs.PrimarySource is not (SeriesMetadataSource.Imdb or SeriesMetadataSource.Tvdb) ||
                !ValidLabel(parent) || labels == null || labels.Count > 5 ||
                labels.Any(label => !ValidLabel(label)) || seasons == null ||
                seasons.Count is < 2 or > 99 || seasons.Distinct().Count() != seasons.Count ||
                seasons.Any(n => n is < 1 or > 99) || datedSeasonCount < 0 || datedSeasonCount > seasons.Count)
            {
                return none;
            }

            var physicalParent = Parse(parent);
            var physical = labels.Select(Parse).Prepend(physicalParent).ToList();
            var years = physical.Where(label => label.Year.HasValue).Select(label => label.Year.Value).Distinct().ToList();

            // For a yearless exact parent, examine ALL plausible premiere
            // years. The candidate year is used only for cross-provider
            // consistency, never as a fabricated physical folder year.
            var yearlessExactParent = years.Count == 0 &&
                labels.All(label => Key(Parse(label).Title) == Key(physicalParent.Title));
            if (!yearlessExactParent && (years.Count != 1 || years[0] > DateTime.UtcNow.Year + 2 ||
                (physicalParent.Year == null && datedSeasonCount < 2)))
            {
                return none;
            }

            var physicalYear = yearlessExactParent ? (int?)null : years[0];
            var terms = physical.Select(label => label.Title).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var keys = terms.Select(Key).ToHashSet(StringComparer.Ordinal);
            var rivals = terms.Select(RivalKey).ToHashSet(StringComparer.Ordinal);
            if (keys.Contains(string.Empty))
            {
                return none;
            }

            // Search every physical spelling, never just the preferred
            // child label. A full page or failed variant cannot prove
            // uniqueness. Inspect all same/unknown-year records including
            // official alternate titles, not just the preferred title hit.
            var pages = terms.Select(term => imdb.SearchTitlesWithDetails(term, null, Types, 100)).ToList();
            if (pages.Any(page => page == null || page.Count == 0 || page.Count >= 100 ||
                page.Any(row => row == null || row.Tconst <= 0 || !Types.Contains(row.TitleType))))
            {
                return none;
            }

            if (pages.SelectMany(page => page).GroupBy(row => row.Tconst)
                .Any(group => group.Select(row => row.StartYear).Distinct().Count() != 1))
            {
                return none;
            }

            var compatible = pages.SelectMany(page => page)
                .Where(row => physicalYear == null || row.StartYear == physicalYear || row.StartYear < 1800 || row.StartYear > DateTime.UtcNow.Year + 2)
                .GroupBy(row => row.Tconst).ToList();
            if (compatible.Count is < 1 or > 12 ||
                compatible.Any(group => group.Select(row => row.StartYear).Distinct().Count() != 1))
            {
                return none;
            }

            var plausible = new List<(ImdbTitleEntry Title, HashSet<string> Names)>();
            foreach (var group in compatible)
            {
                var title = group.First();
                var aliases = imdb.GetImportAlternateTitles(ImdbTsvReader.FormatTconst(title.Tconst));
                if (aliases == null)
                {
                    return none;
                }

                if (aliases.Any(alias => alias == null))
                {
                    return none;
                }

                var names = group.SelectMany(row => new[] { row.PrimaryTitle, row.OriginalTitle })
                    .Concat(aliases.Select(alias => alias.Title))
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .ToList();
                if (names.Any(name => rivals.Contains(RivalKey(name))))
                {
                    plausible.Add((title, names.Select(Key).ToHashSet(StringComparer.Ordinal)));
                }
            }

            if (plausible.Count != 1)
            {
                return none;
            }

            var chosen = plausible[0];
            var year = chosen.Title.StartYear;
            if (year < 1800 || year > DateTime.UtcNow.Year + 2 ||
                (physicalYear.HasValue && year != physicalYear.Value) ||
                (yearlessExactParent && Key(chosen.Title.PrimaryTitle) != Key(physicalParent.Title) &&
                 Key(chosen.Title.OriginalTitle ?? string.Empty) != Key(physicalParent.Title)) ||
                !keys.IsSubsetOf(chosen.Names) ||
                pages.Any(page => !page.Any(row => row.Tconst == chosen.Title.Tconst)))
            {
                return none;
            }

            var id = ImdbTsvReader.FormatTconst(chosen.Title.Tconst);

            // The unfiltered ID-targeted response must contain exactly
            // one TVDb identity; a third provider cannot hide a duplicate.
            var cross = tvdb.SearchForNewSeriesByImdbId(id);
            if (cross == null || cross.Count != 1)
            {
                return none;
            }

            var record = cross[0];
            if (record == null || record.MetadataSource != SeriesMetadataSource.Tvdb ||
                record.TvdbId <= 0 || record.Year != year ||
                !string.Equals(record.ImdbId, id, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(record.Title))
            {
                return none;
            }

            // Require the canonical TVDb title to be an actual official
            // IMDb title/alias. A provider-added year must agree exactly.
            var tvTitle = Parse(record.Title);
            if ((tvTitle.Year.HasValue && tvTitle.Year != year) ||
                !chosen.Names.Contains(Key(tvTitle.Title)))
            {
                return none;
            }

            var knownNames = chosen.Names.Select(RivalKey).Concat(rivals).ToHashSet(StringComparer.Ordinal);
            var tvPages = terms.Select(term => tvdb.SearchForNewSeries(term)).ToList();
            if (tvPages.Any(page => page == null || page.Count == 0) ||
                !tvPages.SelectMany(page => page).Any(candidate => candidate != null &&
                    candidate.TvdbId == record.TvdbId &&
                    string.Equals(candidate.ImdbId, id, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Year == year))
            {
                return none;
            }

            foreach (var candidate in tvPages.SelectMany(page => page))
            {
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.Title))
                {
                    return none;
                }

                var candidateTitle = Parse(candidate.Title);
                if (knownNames.Contains(RivalKey(candidateTitle.Title)) &&
                    (physicalYear == null || candidate.Year == year || candidate.Year < 1800 ||
                     candidate.Year > DateTime.UtcNow.Year + 2 || candidateTitle.Year == year ||
                     (candidateTitle.Year.HasValue && candidateTitle.Year != candidate.Year)) &&
                    (candidate.TvdbId != record.TvdbId ||
                     !string.Equals(candidate.ImdbId, id, StringComparison.OrdinalIgnoreCase) ||
                     candidate.Year != year))
                {
                    return none;
                }
            }

            if (!third.HasMatchingTvdbIdentity(record.TvdbId, record.Title, year, id) ||
                !seasons.All(n => record.Seasons?.Any(season => season.SeasonNumber == n) == true))
            {
                return none;
            }

            // Positive coverage from the independent IMDb episode inventory.
            // Missing numbers are unknown and never eliminate a rival.
            var episodeNumbers = (imdb.GetImportEpisodes(id) ?? new List<ImdbEpisodeEntry>())
                .Where(episode => episode.ParentTconst == chosen.Title.Tconst && episode.EpisodeNumber > 0)
                .Select(episode => episode.SeasonNumber).ToHashSet();
            if (!seasons.All(episodeNumbers.Contains))
            {
                return none;
            }

            if (prefs.PrimarySource == SeriesMetadataSource.Tvdb)
            {
                return new List<Series> { record };
            }

            var owned = SeriesSearchService.MapImdbSeries(id, chosen.Title);
            owned.Seasons = episodeNumbers.Where(n => n > 0).OrderBy(n => n)
                .Select(n => new Season { SeasonNumber = n }).ToList();
            return new List<Series> { owned };
        }
    }
}
