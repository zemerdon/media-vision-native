using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Core.Datastore;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public sealed class TvdbAirDateFallbackSummary
    {
        public int SeriesId { get; set; }
        public string SeriesTitle { get; set; }
        public string ImdbId { get; set; }
        public int MissingDateEpisodes { get; set; }
        public string MetadataOwner { get; set; } = "imdb";
    }

    public sealed class TvdbAirDateFallbackHistory
    {
        public int Id { get; set; }
        public int SeriesId { get; set; }
        public int EpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string ImdbId { get; set; }
        public string ImdbEpisodeId { get; set; }
        public int TvdbId { get; set; }
        public int TvdbEpisodeId { get; set; }
        public string AirDate { get; set; }
        public DateTime AirDateUtc { get; set; }
        public string Decision { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public interface ITvdbAirDateFallbackReviewService
    {
        List<TvdbAirDateFallbackSummary> List();
        TvdbAirDateFallbackPreview Preview(int seriesId);
        List<TvdbAirDateFallbackHistory> History(int seriesId);
        void Apply(int seriesId, int episodeId, string verificationToken);
        void Undo(int seriesId, int episodeId);
    }

    /// <summary>
    /// Series-only fallback queue. Reads are nonmutating; approval changes
    /// only Episodes.AirDate/UTC, guarded by a transaction, existing
    /// IMDb Series ownership, current missing dates and fresh TVDb evidence.
    /// </summary>
    public sealed class TvdbAirDateFallbackReviewService : ITvdbAirDateFallbackReviewService
    {
        private readonly ISeriesService _series;
        private readonly IEpisodeService _episodes;
        private readonly IImdbEpisodeAirDateEnricher _resolver;
        private readonly IMainDatabase _database;
        private readonly Logger _logger;

        public TvdbAirDateFallbackReviewService(
            ISeriesService series,
            IEpisodeService episodes,
            IImdbEpisodeAirDateEnricher resolver,
            IMainDatabase database,
            Logger logger)
        {
            _series = series;
            _episodes = episodes;
            _resolver = resolver;
            _database = database;
            _logger = logger;
        }

        public List<TvdbAirDateFallbackSummary> List()
        {
            var owned = _series.GetAllSeries()
                .Where(series => series.MetadataSource == SeriesMetadataSource.Imdb)
                .ToList();

            var result = new List<TvdbAirDateFallbackSummary>();

            // This is database-only: never make a TVDb HTTP request when
            // just opening the queue for a large library.
            for (var index = 0; index < owned.Count; index += 250)
            {
                var chunk = owned.Skip(index).Take(250).ToList();
                var missing = _episodes.GetEpisodesBySeries(chunk.Select(s => s.Id).ToList())
                    .Where(NeedsDate)
                    .GroupBy(e => e.SeriesId)
                    .ToDictionary(group => group.Key, group => group.Count());

                foreach (var series in chunk)
                {
                    if (!missing.TryGetValue(series.Id, out var count) || count == 0)
                    {
                        continue;
                    }

                    result.Add(new TvdbAirDateFallbackSummary
                    {
                        SeriesId = series.Id,
                        SeriesTitle = series.Title,
                        ImdbId = series.ImdbId,
                        MissingDateEpisodes = count
                    });
                }
            }

            return result.OrderBy(row => row.SeriesTitle).ToList();
        }

        public TvdbAirDateFallbackPreview Preview(int seriesId)
        {
            var series = RequireImdbOwner(seriesId);
            var episodes = _episodes.GetEpisodeBySeries(seriesId);
            return _resolver.Preview(series, episodes);
        }

        public List<TvdbAirDateFallbackHistory> History(int seriesId)
        {
            RequireImdbOwner(seriesId);
            using var connection = _database.OpenConnection();
            return connection.Query<TvdbAirDateFallbackHistory>(
                @"SELECT * FROM SeriesTvdbAirDateFallbackHistory
                  WHERE SeriesId = @seriesId ORDER BY Id DESC LIMIT 200",
                new { seriesId }).ToList();
        }

        public void Apply(int seriesId, int episodeId, string verificationToken)
        {
            if (episodeId <= 0 || string.IsNullOrWhiteSpace(verificationToken))
            {
                throw new InvalidOperationException("A current verified episode candidate is required.");
            }

            // Always re-fetch the full source evidence before a write. The
            // caller can neither supply nor forge a candidate date.
            var preview = Preview(seriesId);
            var row = preview.Episodes.SingleOrDefault(e => e.EpisodeId == episodeId);
            if (row == null ||
                (row.Status != "review" && row.Status != "verified") ||
                !row.AirDateUtc.HasValue ||
                row.TvdbEpisodeId <= 0 ||
                !string.Equals(row.VerificationToken, verificationToken, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("TVDb evidence changed. Review and confirm the current candidate again.");
            }

            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();

            var updated = connection.Execute(
                @"UPDATE Episodes SET AirDate = @airDate, AirDateUtc = @airDateUtc
                  WHERE Id = @episodeId AND SeriesId = @seriesId
                    AND (AirDate IS NULL OR AirDate = '')
                    AND AirDateUtc IS NULL
                    AND ForeignId = @imdbEpisodeId
                    AND SeasonNumber = @seasonNumber
                    AND EpisodeNumber = @episodeNumber
                    AND EXISTS (
                      SELECT 1 FROM Series
                      WHERE Id = @seriesId
                        AND MetadataSource = @imdbOwner
                        AND ImdbId = @imdbId
                    )",
                new
                {
                    episodeId,
                    seriesId,
                    airDate = row.AirDate,
                    airDateUtc = row.AirDateUtc.Value,
                    imdbEpisodeId = row.ImdbEpisodeId,
                    seasonNumber = row.SeasonNumber,
                    episodeNumber = row.EpisodeNumber,
                    imdbOwner = (int)SeriesMetadataSource.Imdb,
                    imdbId = preview.ImdbId
                },
                transaction);

            if (updated != 1)
            {
                transaction.Rollback();
                throw new InvalidOperationException("Episode or metadata ownership changed. Refresh before applying.");
            }

            AppendHistory(connection, transaction, preview, row, "approved", DateTime.UtcNow);
            transaction.Commit();
            _logger.Info(
                "Operator approved TVDb air date for IMDb-owned Series {0}, episode {1}",
                seriesId,
                episodeId);
        }

        public void Undo(int seriesId, int episodeId)
        {
            var series = RequireImdbOwner(seriesId);
            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            var last = connection.QueryFirstOrDefault<TvdbAirDateFallbackHistory>(
                @"SELECT * FROM SeriesTvdbAirDateFallbackHistory
                  WHERE SeriesId = @seriesId AND EpisodeId = @episodeId
                  ORDER BY Id DESC LIMIT 1",
                new { seriesId, episodeId },
                transaction);

            if (last == null || last.Decision != "approved" ||
                !string.Equals(last.ImdbId, series.ImdbId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("No currently approved TVDb date is available to undo.");
            }

            var updated = connection.Execute(
                @"UPDATE Episodes SET AirDate = NULL, AirDateUtc = NULL
                  WHERE Id = @episodeId AND SeriesId = @seriesId
                    AND AirDate = @airDate
                    AND AirDateUtc = (
                      SELECT AirDateUtc FROM SeriesTvdbAirDateFallbackHistory
                      WHERE Id = @historyId AND SeriesId = @seriesId
                        AND EpisodeId = @episodeId AND Decision = 'approved'
                    )
                    AND ForeignId = @imdbEpisodeId
                    AND SeasonNumber = @seasonNumber
                    AND EpisodeNumber = @episodeNumber
                    AND EXISTS (
                      SELECT 1 FROM Series
                      WHERE Id = @seriesId AND MetadataSource = @imdbOwner
                        AND ImdbId = @imdbId
                    )",
                new
                {
                    episodeId,
                    seriesId,
                    airDate = last.AirDate,
                    historyId = last.Id,
                    imdbEpisodeId = last.ImdbEpisodeId,
                    seasonNumber = last.SeasonNumber,
                    episodeNumber = last.EpisodeNumber,
                    imdbOwner = (int)SeriesMetadataSource.Imdb,
                    imdbId = series.ImdbId
                },
                transaction);

            if (updated != 1)
            {
                transaction.Rollback();
                throw new InvalidOperationException("Air date has changed since approval. Undo was refused.");
            }

            connection.Execute(
                @"INSERT INTO SeriesTvdbAirDateFallbackHistory
                  (SeriesId, EpisodeId, SeasonNumber, EpisodeNumber,
                   ImdbId, ImdbEpisodeId, TvdbId, TvdbEpisodeId, AirDate, AirDateUtc,
                   Decision, UpdatedAtUtc)
                  VALUES (@SeriesId, @EpisodeId, @SeasonNumber, @EpisodeNumber,
                          @ImdbId, @ImdbEpisodeId, @TvdbId, @TvdbEpisodeId, @AirDate, @AirDateUtc,
                          'undone', @UpdatedAtUtc)",
                new
                {
                    last.SeriesId,
                    last.EpisodeId,
                    last.SeasonNumber,
                    last.EpisodeNumber,
                    last.ImdbId,
                    last.ImdbEpisodeId,
                    last.TvdbId,
                    last.TvdbEpisodeId,
                    last.AirDate,
                    last.AirDateUtc,
                    UpdatedAtUtc = DateTime.UtcNow
                },
                transaction);
            transaction.Commit();
        }

        private static bool NeedsDate(Episode episode)
        {
            return episode != null && !episode.AirDateUtc.HasValue &&
                string.IsNullOrWhiteSpace(episode.AirDate);
        }

        private Series RequireImdbOwner(int seriesId)
        {
            var series = seriesId > 0 ? _series.GetSeries(seriesId) : null;
            if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                throw new InvalidOperationException("Only currently IMDb-owned Series can use Manage TVDb Fallback.");
            }

            return series;
        }

        private static void AppendHistory(
            System.Data.IDbConnection connection,
            System.Data.IDbTransaction transaction,
            TvdbAirDateFallbackPreview preview,
            TvdbAirDateFallbackRow row,
            string decision,
            DateTime updatedAtUtc)
        {
            connection.Execute(
                @"INSERT INTO SeriesTvdbAirDateFallbackHistory
                  (SeriesId, EpisodeId, SeasonNumber, EpisodeNumber,
                   ImdbId, ImdbEpisodeId, TvdbId, TvdbEpisodeId, AirDate, AirDateUtc,
                   Decision, UpdatedAtUtc)
                  VALUES (@seriesId, @episodeId, @seasonNumber, @episodeNumber,
                          @imdbId, @imdbEpisodeId, @tvdbId, @tvdbEpisodeId, @airDate, @airDateUtc,
                          @decision, @updatedAtUtc)",
                new
                {
                    seriesId = preview.SeriesId,
                    episodeId = row.EpisodeId,
                    seasonNumber = row.SeasonNumber,
                    episodeNumber = row.EpisodeNumber,
                    imdbId = preview.ImdbId,
                    imdbEpisodeId = row.ImdbEpisodeId,
                    tvdbId = preview.TvdbId,
                    tvdbEpisodeId = row.TvdbEpisodeId,
                    airDate = row.AirDate,
                    airDateUtc = row.AirDateUtc.Value,
                    decision,
                    updatedAtUtc
                },
                transaction);
        }
    }
}
