using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    /// <summary>
    /// A conservative, lookup-only current numbered-season capacity for a production. Partial IMDb episode lists, missing year/status and
    /// single-provider totals are NOT enough to eliminate an identity.
    /// Both separately sourced Series season and episode inventories
    /// must agree on the same contiguous 1..N numbering and IMDb identity.
    /// For a continuing series it is a CURRENT provider count, not a final
    /// lifetime total. Both provider inventories may be outdated; this is
    /// conditional corroboration, not guaranteed completeness.
    /// </summary>
    public static class SeriesImportSeasonCapacity
    {
        public static int? CorroboratedSeasonCount(
            Series imdbCandidate,
            Series tvdbCandidate,
            IReadOnlyCollection<Episode> tvdbEpisodes)
        {
            if (imdbCandidate == null || tvdbCandidate == null ||
                imdbCandidate.MetadataSource != SeriesMetadataSource.Imdb ||
                tvdbCandidate.MetadataSource != SeriesMetadataSource.Tvdb ||
                (imdbCandidate.Status != SeriesStatusType.Ended &&
                 imdbCandidate.Status != SeriesStatusType.Continuing) ||
                imdbCandidate.Status != tvdbCandidate.Status ||
                tvdbCandidate.TvdbId <= 0 ||
                string.IsNullOrWhiteSpace(imdbCandidate.ImdbId) ||
                !string.Equals(imdbCandidate.ImdbId, tvdbCandidate.ImdbId, StringComparison.OrdinalIgnoreCase) ||
                imdbCandidate.Year <= 0 || tvdbCandidate.Year <= 0 ||
                Math.Abs(imdbCandidate.Year - tvdbCandidate.Year) > 1 ||
                tvdbEpisodes == null)
            {
                return null;
            }

            // Season 00 is specials; a positive season outside our bounded
            // observed-number domain invalidates the current-count claim,
            // rather than silently pretending later seasons do not exist.
            if (imdbCandidate.Seasons?.Any(season => season.SeasonNumber > 99) == true ||
                tvdbCandidate.Seasons?.Any(season => season.SeasonNumber > 99) == true ||
                tvdbEpisodes.Any(episode => episode.SeasonNumber > 99))
            {
                return null;
            }

            var imdb = PositiveSeasons(imdbCandidate.Seasons?.Select(season => season.SeasonNumber));
            var tvdb = PositiveSeasons(tvdbCandidate.Seasons?.Select(season => season.SeasonNumber));
            var tvdbEpisodeSeasons = PositiveSeasons(tvdbEpisodes.Select(episode => episode.SeasonNumber));

            if (imdb.Count == 0 || tvdb.Count == 0 || tvdbEpisodeSeasons.Count == 0 ||
                !imdb.SetEquals(tvdb) || !imdb.SetEquals(tvdbEpisodeSeasons))
            {
                return null;
            }

            var maximum = imdb.Max();
            if (maximum > 99 || imdb.Count != maximum)
            {
                // A gap in numbering means we cannot claim a consistent,
                // contiguous current inventory of numbered seasons.
                return null;
            }

            return maximum;
        }

        private static HashSet<int> PositiveSeasons(IEnumerable<int> seasons)
        {
            return seasons?.Where(n => n > 0 && n <= 99).ToHashSet() ?? new HashSet<int>();
        }
    }
}
