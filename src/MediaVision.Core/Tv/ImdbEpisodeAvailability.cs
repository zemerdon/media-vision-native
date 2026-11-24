using System;
using System.Linq;
using MediaVision.Core.MetadataSource;

namespace MediaVision.Core.Tv
{
    // An IMDb episode's existence is independent of its air date. Unknown
    // airing time is NOT evidence that a continuing Series episode has aired.
    public static class ImdbEpisodeAvailability
    {
        public static bool IsConfirmedImdbEpisode(Episode episode, Series series)
        {
            return episode != null && series != null &&
                   series.MetadataSource == SeriesMetadataSource.Imdb &&
                   series.Id > 0 && episode.SeriesId == series.Id &&
                   episode.SeasonNumber > 0 && episode.EpisodeNumber > 0 &&
                   !episode.UnverifiedSceneNumbering &&
                   IsImdbId(series.ImdbId) && IsImdbId(episode.ForeignId);
        }

        public static bool CanSearchMissing(Episode episode, Series series, DateTime now, bool userInvoked)
        {
            if (episode == null || episode.HasFile)
            {
                return false;
            }

            if (episode.AirDateUtc.HasValue)
            {
                // Preserve the existing air-date gate for normal TVDb and IMDb
                // episodes; a future date must never be overridden by IMDb.
                return episode.AirDateUtc.Value < now;
            }

            if (!IsConfirmedImdbEpisode(episode, series) ||
                series.Status is SeriesStatusType.Upcoming or SeriesStatusType.Deleted)
            {
                return false;
            }

            // Ended Series are safe for standard automatic missing search.
            // Continuing undated Series require an explicit user search:
            // the IMDb index proves existence, not that an episode aired.
            return series.Status == SeriesStatusType.Ended || userInvoked;
        }

        private static bool IsImdbId(string id)
        {
            return id != null && id.Length >= 9 &&
                   id.StartsWith("tt", StringComparison.Ordinal) &&
                   id.Skip(2).All(c => c >= '0' && c <= '9');
        }
    }
}
