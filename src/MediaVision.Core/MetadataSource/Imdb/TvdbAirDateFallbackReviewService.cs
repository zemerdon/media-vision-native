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

    public sealed class SeriesMetadataFallbackStatus
    {
        public int SeriesId { get; set; }
        public int TvdbDateEpisodes { get; set; }

        // Only verified, persisted evidence can authorize a visible
        // fallback icon. A TMDb Series enrichment recorder does not yet
        // exist; never infer fallback from a TMDb ID or provider settings.
        public List<string> Sources { get; set; } = new();
    }

    public sealed class TvdbAirDateFallbackApproval
    {
        public int EpisodeId { get; set; }
        public string VerificationToken { get; set; }
    }

    public interface ITvdbAirDateFallbackReviewService
    {
        List<TvdbAirDateFallbackSummary> List();
        TvdbAirDateFallbackPreview Preview(int seriesId);
        SeriesMetadataFallbackStatus Status(int seriesId);
        List<TvdbAirDateFallbackHistory> History(int seriesId);
        void Apply(int seriesId, int episodeId, string verificationToken, int tvdbEpisodeId = 0);
        int SyncVerified(int seriesId);
        int ApplyVerified(int seriesId, IReadOnlyList<TvdbAirDateFallbackApproval> approvals);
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

        public SeriesMetadataFallbackStatus Status(int seriesId)
        {
            var result = new SeriesMetadataFallbackStatus { SeriesId = seriesId };
            var series = seriesId > 0 ? _series.GetSeries(seriesId) : null;
            if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                return result;
            }

            using var connection = _database.OpenConnection();

            // The latest decision must still be approved AND the current
            // episode date/identity must match the original audit record.
            // Undone or operator-edited dates are not active fallbacks.
            result.TvdbDateEpisodes = connection.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM Episodes episode
                  JOIN (
                    SELECT EpisodeId, MAX(Id) AS LatestHistoryId
                    FROM SeriesTvdbAirDateFallbackHistory
                    WHERE SeriesId = @seriesId GROUP BY EpisodeId
                  ) latest ON latest.EpisodeId = episode.Id
                  JOIN SeriesTvdbAirDateFallbackHistory history
                    ON history.Id = latest.LatestHistoryId
                  WHERE episode.SeriesId = @seriesId
                    AND history.Decision IN ('approved', 'auto-approved')
                    AND episode.ForeignId = history.ImdbEpisodeId
                    AND episode.SeasonNumber = history.SeasonNumber
                    AND episode.EpisodeNumber = history.EpisodeNumber
                    AND episode.AirDate = history.AirDate
                    AND episode.AirDateUtc = history.AirDateUtc",
                new { seriesId });
            if (result.TvdbDateEpisodes > 0)
            {
                result.Sources.Add("tvdb");
            }

            return result;
        }

        public List<TvdbAirDateFallbackHistory> History(int seriesId)
        {
            RequireImdbOwner(seriesId);
            using var connection = _database.OpenConnection();
            return connection.Query<TvdbAirDateFallbackHistory>(
                @"SELECT * FROM SeriesTvdbAirDateFallbackHistory
                  WHERE SeriesId = @seriesId ORDER BY Id DESC LIMIT 2000",
                new { seriesId }).ToList();
        }

        public void Apply(int seriesId, int episodeId, string verificationToken, int tvdbEpisodeId = 0)
        {
            if (episodeId <= 0 || string.IsNullOrWhiteSpace(verificationToken))
            {
                throw new InvalidOperationException("A current reviewed episode candidate is required.");
            }

            // The client can only select a server-supplied TVDb candidate,
            // never supply a date or change the underlying IMDb episode.
            var preview = Preview(seriesId);
            var row = preview.Episodes.SingleOrDefault(e => e.EpisodeId == episodeId);
            if (preview.Blockers.Count > 0 ||
                row == null || row.Status == "verified" ||
                string.IsNullOrWhiteSpace(row.ImdbEpisodeId) ||
                !string.Equals(
                    Parser.Parser.NormalizeImdbId(row.ImdbEpisodeId),
                    row.ImdbEpisodeId,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Only unresolved IMDb-owned episode dates can be approved.");
            }

            TvdbAirDateFallbackRow selected = null;
            if (tvdbEpisodeId > 0)
            {
                var candidate = row.Candidates.SingleOrDefault(
                    item => item.TvdbEpisodeId == tvdbEpisodeId &&
                        string.Equals(item.VerificationToken, verificationToken, StringComparison.Ordinal));
                if (candidate != null && !string.IsNullOrWhiteSpace(row.ImdbEpisodeId))
                {
                    selected = new TvdbAirDateFallbackRow
                    {
                        EpisodeId = row.EpisodeId,
                        SeasonNumber = row.SeasonNumber,
                        EpisodeNumber = row.EpisodeNumber,
                        ImdbEpisodeId = row.ImdbEpisodeId,
                        ImdbTitle = row.ImdbTitle,
                        TvdbEpisodeId = candidate.TvdbEpisodeId,
                        TvdbTitle = candidate.Title,
                        AirDate = candidate.AirDate,
                        AirDateUtc = candidate.AirDateUtc
                    };
                }
            }
            else if (row.Status == "review" &&
                string.Equals(row.VerificationToken, verificationToken, StringComparison.Ordinal))
            {
                // Preserve existing review approvals from older clients.
                selected = row;
            }

            if (selected == null || !selected.AirDateUtc.HasValue ||
                selected.TvdbEpisodeId <= 0 ||
                (tvdbEpisodeId > 0 &&
                    !string.Equals(TvdbAirDateFallbackToken.ForRow(
                        preview.ImdbId,
                        preview.TvdbId,
                        selected),
                    verificationToken,
                    StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("The candidate evidence changed. Review the proposed TVDb title again.");
            }

            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();

            // A TVDb episode already actively assigned to another IMDb row
            // cannot be selected again, even via another review dropdown.
            var inUse = connection.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM Episodes episode
                  JOIN (
                    SELECT EpisodeId, MAX(Id) AS LatestHistoryId
                    FROM SeriesTvdbAirDateFallbackHistory
                    WHERE SeriesId = @seriesId GROUP BY EpisodeId
                  ) latest ON latest.EpisodeId = episode.Id
                  JOIN SeriesTvdbAirDateFallbackHistory history
                    ON history.Id = latest.LatestHistoryId
                  WHERE episode.SeriesId = @seriesId
                    AND episode.Id <> @episodeId
                    AND history.TvdbEpisodeId = @tvdbEpisodeId
                    AND history.Decision IN ('approved', 'auto-approved')
                    AND episode.AirDate = history.AirDate
                    AND episode.AirDateUtc = history.AirDateUtc",
                new
                {
                    seriesId,
                    episodeId,
                    tvdbEpisodeId = selected.TvdbEpisodeId
                },
                transaction);
            if (inUse > 0)
            {
                throw new InvalidOperationException(
                    "This TVDb episode is already assigned to another IMDb episode.");
            }

            ApplyDate(connection, transaction, preview, selected);
            transaction.Commit();
            _logger.Info(
                "Operator approved an ambiguous TVDb date for IMDb Series {0}, episode {1}",
                seriesId,
                episodeId);
        }

        public int SyncVerified(int seriesId)
        {
            // This write is called explicitly by the UI's read-only review
            // workflow, never from GET. Ordinary IMDb metadata refreshes
            // already inherit the same verified dates automatically.
            var preview = Preview(seriesId);
            if (preview.Blockers.Count > 0 || preview.Verified == 0)
            {
                return 0;
            }

            var verified = preview.Episodes
                .Where(row => row.Status == "verified" &&
                    row.AirDateUtc.HasValue &&
                    !string.IsNullOrWhiteSpace(row.AirDate) &&
                    !string.IsNullOrWhiteSpace(row.ImdbTitle) &&
                    row.TvdbEpisodeId > 0 &&
                    !string.IsNullOrWhiteSpace(row.VerificationToken))
                .ToList();
            if (verified.Count != preview.Verified ||
                verified.Select(row => row.TvdbEpisodeId).Distinct().Count() != verified.Count)
            {
                throw new InvalidOperationException(
                    "Only uniquely matched TVDb dates can be inherited automatically.");
            }

            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            foreach (var row in verified)
            {
                ApplyDate(connection, transaction, preview, row, "auto-approved");
            }

            transaction.Commit();
            _logger.Info(
                "Automatically inherited {0} verified TVDb dates for IMDb Series {1}",
                verified.Count,
                seriesId);
            return verified.Count;
        }

        /// <summary>
        /// Applies the entire explicitly confirmed verified snapshot for ONE
        /// IMDb-owned Series. Review and unmatched candidates can never enter
        /// this operation. An outdated preview, partial set or DB conflict
        /// rejects the entire transaction; no partial dates or audit history.
        /// </summary>
        public int ApplyVerified(int seriesId, IReadOnlyList<TvdbAirDateFallbackApproval> approvals)
        {
            if (approvals == null || approvals.Count == 0 || approvals.Count > 500 ||
                approvals.Any(item => item == null ||
                    item.EpisodeId <= 0 ||
                    string.IsNullOrWhiteSpace(item.VerificationToken)) ||
                approvals.Select(item => item.EpisodeId).Distinct().Count() != approvals.Count)
            {
                throw new InvalidOperationException("A nonempty, unique verified candidate snapshot (maximum 500) is required.");
            }

            // Re-fetch source evidence ONCE immediately before any write.
            // The caller cannot add arbitrary dates or choose review rows.
            var preview = Preview(seriesId);
            var verified = preview.Episodes
                .Where(row => row.Status == "verified" &&
                    row.AirDateUtc.HasValue &&
                    !string.IsNullOrWhiteSpace(row.AirDate) &&
                    row.TvdbEpisodeId > 0 &&
                    !string.IsNullOrWhiteSpace(row.VerificationToken))
                .ToList();
            if (preview.Blockers.Count != 0 ||
                verified.Count != preview.Verified ||
                verified.Count != approvals.Count)
            {
                throw new InvalidOperationException("The verified TVDb episode snapshot changed. Refresh before applying.");
            }

            var byEpisodeId = approvals.ToDictionary(item => item.EpisodeId);
            if (verified.Any(row =>
                !byEpisodeId.TryGetValue(row.EpisodeId, out var expected) ||
                !string.Equals(row.VerificationToken, expected.VerificationToken, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("TVDb evidence or the verified episode set changed. Review again.");
            }

            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();

            // Each UPDATE verifies DB ownership, IMDb episode identity,
            // numbering and the current date's absence. A failure rolls
            // back every preceding row and its provenance audit record.
            foreach (var row in verified)
            {
                ApplyDate(connection, transaction, preview, row);
            }

            transaction.Commit();
            _logger.Info(
                "Operator approved {0} independently verified TVDb dates for IMDb Series {1}",
                verified.Count,
                seriesId);
            return verified.Count;
        }

        private static void ApplyDate(
            System.Data.IDbConnection connection,
            System.Data.IDbTransaction transaction,
            TvdbAirDateFallbackPreview preview,
            TvdbAirDateFallbackRow row,
            string decision = "approved")
        {
            var updated = connection.Execute(
                @"UPDATE Episodes SET AirDate = @airDate, AirDateUtc = @airDateUtc
                  WHERE Id = @episodeId AND SeriesId = @seriesId
                    AND (AirDate IS NULL OR AirDate = '')
                    AND AirDateUtc IS NULL
                    AND ForeignId = @imdbEpisodeId
                    AND (@imdbTitle IS NULL OR Title = @imdbTitle)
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
                    episodeId = row.EpisodeId,
                    seriesId = preview.SeriesId,
                    airDate = row.AirDate,
                    airDateUtc = row.AirDateUtc.Value,
                    imdbEpisodeId = row.ImdbEpisodeId,
                    imdbTitle = row.ImdbTitle,
                    seasonNumber = row.SeasonNumber,
                    episodeNumber = row.EpisodeNumber,
                    imdbOwner = (int)SeriesMetadataSource.Imdb,
                    imdbId = preview.ImdbId
                },
                transaction);

            if (updated != 1)
            {
                throw new InvalidOperationException("Episode, date or IMDb ownership changed. No unverified date was saved.");
            }

            AppendHistory(connection, transaction, preview, row, decision, DateTime.UtcNow);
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

            if (last == null ||
                (last.Decision != "approved" && last.Decision != "auto-approved") ||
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
                        AND EpisodeId = @episodeId AND Decision IN ('approved', 'auto-approved')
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
