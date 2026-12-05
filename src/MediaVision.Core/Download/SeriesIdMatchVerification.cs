using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Tv;

namespace MediaVision.Core.Download
{
    // Proof shared by the RSS grab decision and the completed-download importer.
    // A provider ID alone must never turn an ambiguous yearless release into an
    // automatically imported file.
    public static class SeriesIdMatchVerification
    {
        private static readonly Regex WordRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
        private static readonly Regex PartNumberRegex = new(@"\((\d+)\)\s*$", RegexOptions.Compiled);

        // Every populated provider identifier must agree. At least one
        // canonical identifier is required; an upstream ID-only match
        // without any actual provider evidence is not independently safe.
        public static bool HasVerifiedProviderIdentity(int tvdbId, int tvRageId, string imdbId, Series series)
        {
            if (series == null || tvdbId < 0 || tvRageId < 0)
            {
                return false;
            }

            var hasTvdb = tvdbId > 0;
            var hasTvRage = tvRageId > 0;
            var hasImdb = !string.IsNullOrWhiteSpace(imdbId);
            return (hasTvdb || hasTvRage || hasImdb) &&
                   (!hasTvdb || tvdbId == series.TvdbId) &&
                   (!hasTvRage || tvRageId == series.TvRageId) &&
                   (!hasImdb || string.Equals(imdbId, series.ImdbId, StringComparison.OrdinalIgnoreCase));
        }

        // On completion read the immutable grab-history provider evidence
        // strictly: malformed or duplicate saved keys cannot quietly become
        // "missing" IDs while a different provider happens to match.
        public static bool HasVerifiedHistoryProviderIdentity(IReadOnlyDictionary<string, string> data, Series series)
        {
            if (data == null ||
                !TryReadProviderId(data, "tvdbId", out var tvdbId) ||
                !TryReadProviderId(data, "tvRageId", out var tvRageId))
            {
                return false;
            }

            var imdbValues = data.Where(pair =>
                string.Equals(pair.Key, "imdbId", StringComparison.OrdinalIgnoreCase))
                .Select(pair => pair.Value)
                .ToList();

            return imdbValues.Count <= 1 &&
                   HasVerifiedProviderIdentity(tvdbId, tvRageId, imdbValues.SingleOrDefault(), series);
        }

        private static bool TryReadProviderId(IReadOnlyDictionary<string, string> data, string key, out int id)
        {
            id = 0;
            var values = data.Where(pair =>
                string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                .Select(pair => pair.Value)
                .ToList();

            if (values.Count > 1)
            {
                return false;
            }

            if (values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
            {
                return true;
            }

            return int.TryParse(values[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && id >= 0;
        }

        public static bool SupportsAutomaticImport(ParsedEpisodeInfo parsed, Series series, IReadOnlyCollection<Episode> episodes)
        {
            if (parsed == null || series == null || string.IsNullOrWhiteSpace(series.Title) ||
                parsed.IsMultiSeason || parsed.FullSeason || parsed.IsAbsoluteNumbering ||
                parsed.IsDaily || parsed.SeasonNumber is not > 0 ||
                parsed.EpisodeNumbers == null || parsed.EpisodeNumbers.Length != 1 ||
                episodes == null || episodes.Count != 1)
            {
                return false;
            }

            var episode = episodes.Single();
            if (episode == null || episode.Id <= 0 || episode.SeriesId != series.Id ||
                episode.SeasonNumber != parsed.SeasonNumber ||
                episode.EpisodeNumber != parsed.EpisodeNumbers[0])
            {
                return false;
            }

            var parsedYear = parsed.SeriesTitleInfo?.Year ?? 0;
            if (parsedYear != 0 && parsedYear != series.Year)
            {
                return false;
            }

            var parsedTitle = parsed.SeriesTitle.CleanSeriesTitle();
            if (string.IsNullOrEmpty(parsedTitle))
            {
                return false;
            }

            // A full, explicitly matching canonical title is independently
            // identifying. In particular, never infer an omitted year from
            // a bare title that belongs to a year-qualified Series.
            if (string.Equals(parsedTitle, series.Title.CleanSeriesTitle(), StringComparison.Ordinal))
            {
                return true;
            }

            if (series.Year <= 0 || parsedYear != 0)
            {
                return false;
            }

            var suffix = " (" + series.Year.ToString(CultureInfo.InvariantCulture) + ")";
            if (!series.Title.EndsWith(suffix, StringComparison.Ordinal))
            {
                return false;
            }

            var bareTitle = series.Title.Substring(0, series.Title.Length - suffix.Length);
            if (!string.Equals(parsedTitle, bareTitle.CleanSeriesTitle(), StringComparison.Ordinal))
            {
                return false;
            }

            // An exact episode-title prefix, immediately following the parsed
            // episode number, is required in addition to the canonical ID and
            // the episode number. No substring/fuzzy/title-year guessing.
            if (string.IsNullOrWhiteSpace(episode.Title) ||
                string.IsNullOrWhiteSpace(parsed.ReleaseTokens))
            {
                return false;
            }

            var normalizedEpisodeTitle = PartNumberRegex.Replace(episode.Title, " Part $1");
            var expected = Words(normalizedEpisodeTitle);
            var actual = Words(parsed.ReleaseTokens);
            return expected.Count > 0 && actual.Count >= expected.Count &&
                   expected.Select((word, index) =>
                       string.Equals(word, actual[index], StringComparison.Ordinal)).All(result => result);
        }

        private static List<string> Words(string value)
        {
            return WordRegex.Matches(value ?? string.Empty)
                .Select(match => match.Value.ToLowerInvariant())
                .ToList();
        }
    }
}
