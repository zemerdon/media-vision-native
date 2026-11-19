#pragma warning disable SA1117, SA1408, SA1513 // Local presentation of function arguments; semantic validation and tests remain enabled.
using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Tv
{
    public class SeriesEpisodeIdentityLink
    {
        public int EpisodeId { get; set; }
        public int SeriesId { get; set; }
        public int TvdbEpisodeId { get; set; }
        public string ImdbEpisodeId { get; set; }
        public string PreviousForeignId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public int EpisodeFileId { get; set; }
        public bool Monitored { get; set; }
        public string Evidence { get; set; }
        public string Decision { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class SeriesEpisodeIdentityHistoryEntry
    {
        public int Id { get; set; }
        public int EpisodeId { get; set; }
        public int SeriesId { get; set; }
        public string Action { get; set; }
        public string ImdbEpisodeId { get; set; }
        public string PreviousForeignId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public int EpisodeFileId { get; set; }
        public string Evidence { get; set; }
        public DateTime RecordedAtUtc { get; set; }
    }

    public class SeriesEpisodeIdentityAppliedCount
    {
        public int SeriesId { get; set; }
        public int Applied { get; set; }
    }

    public class SeriesEpisodeIdentityExclusion
    {
        public int SeriesId { get; set; }
        public bool Excluded { get; set; }
    }

    public interface ISeriesEpisodeIdentityStore
    {
        List<SeriesEpisodeIdentityLink> GetLinks(int seriesId);
        List<SeriesEpisodeIdentityHistoryEntry> GetHistory(int seriesId);
        Dictionary<int, int> GetAppliedCounts();
        Dictionary<int, bool> GetExclusions();
        void SetSeriesExcluded(int seriesId, bool excluded);
        void SetEpisodeIgnored(Episode episode, bool ignored);
        int Apply(int seriesId, IReadOnlyList<SeriesEpisodeIdentityRow> verified);
        void Undo(Episode episode);
    }

    // Deliberately uses only main DB tables owned by Series. Updates are
    // conditional and transactional; no Series numbering, monitoring, files,
    // titles, air dates, paths, queues, Movie records or provider settings.
    public class SeriesEpisodeIdentityStore : ISeriesEpisodeIdentityStore
    {
        private readonly IMainDatabase _database;

        public SeriesEpisodeIdentityStore(IMainDatabase database)
        {
            _database = database;
        }

        public List<SeriesEpisodeIdentityLink> GetLinks(int seriesId)
        {
            using var connection = _database.OpenConnection();
            return connection.Query<SeriesEpisodeIdentityLink>(
                "SELECT * FROM SeriesEpisodeIdentityLinks WHERE SeriesId = @seriesId",
                new { seriesId }).ToList();
        }

        public List<SeriesEpisodeIdentityHistoryEntry> GetHistory(int seriesId)
        {
            using var connection = _database.OpenConnection();
            return connection.Query<SeriesEpisodeIdentityHistoryEntry>(
                @"SELECT * FROM SeriesEpisodeIdentityHistory WHERE SeriesId = @seriesId
                  ORDER BY Id DESC LIMIT 200",
                new { seriesId }).ToList();
        }

        public Dictionary<int, int> GetAppliedCounts()
        {
            using var connection = _database.OpenConnection();
            return connection.Query<SeriesEpisodeIdentityAppliedCount>(
                @"SELECT SeriesId, COUNT(*) AS Applied
                  FROM SeriesEpisodeIdentityLinks
                  WHERE Decision = 'applied' GROUP BY SeriesId")
                .ToDictionary(row => row.SeriesId, row => row.Applied);
        }

        public Dictionary<int, bool> GetExclusions()
        {
            using var connection = _database.OpenConnection();
            return connection.Query<SeriesEpisodeIdentityExclusion>(
                "SELECT SeriesId, Excluded FROM SeriesEpisodeIdentityExclusions")
                .ToDictionary(row => row.SeriesId, row => row.Excluded);
        }

        public void SetSeriesExcluded(int seriesId, bool excluded)
        {
            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            connection.Execute(
                @"DELETE FROM SeriesEpisodeIdentityExclusions WHERE SeriesId = @seriesId",
                new { seriesId }, transaction);
            connection.Execute(
                @"INSERT INTO SeriesEpisodeIdentityExclusions
                  (SeriesId, Excluded, UpdatedAtUtc) VALUES
                  (@seriesId, @excluded, @now)",
                new { seriesId, excluded, now = DateTime.UtcNow }, transaction);
            transaction.Commit();
        }

        public void SetEpisodeIgnored(Episode episode, bool ignored)
        {
            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            var current = connection.QuerySingleOrDefault<SeriesEpisodeIdentityLink>(
                "SELECT * FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                new { id = episode.Id }, transaction);
            if (current?.Decision == "applied")
            {
                throw new InvalidOperationException(
                    "An applied mapping cannot be excluded until it is safely undone.");
            }

            connection.Execute(
                "DELETE FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                new { id = episode.Id }, transaction);
            if (ignored)
            {
                connection.Execute(
                    @"INSERT INTO SeriesEpisodeIdentityLinks
                      (EpisodeId, SeriesId, TvdbEpisodeId, ImdbEpisodeId, PreviousForeignId,
                       SeasonNumber, EpisodeNumber, EpisodeFileId, Monitored, Evidence, Decision, UpdatedAtUtc)
                      VALUES (@EpisodeId, @SeriesId, @TvdbEpisodeId, '', @ForeignId,
                      @SeasonNumber, @EpisodeNumber, @EpisodeFileId, @Monitored,
                      'Operator excluded episode', 'ignored', @now)",
                    new
                    {
                        EpisodeId = episode.Id,
                        episode.SeriesId,
                        TvdbEpisodeId = episode.TvdbId,
                        episode.ForeignId,
                        episode.SeasonNumber,
                        episode.EpisodeNumber,
                        episode.EpisodeFileId,
                        episode.Monitored,
                        now = DateTime.UtcNow
                    }, transaction);
            }

            InsertHistory(connection, transaction,
                episode, ignored ? "excluded" : "retried", "",
                episode.ForeignId, "Operator decision");
            transaction.Commit();
        }

        public int Apply(int seriesId, IReadOnlyList<SeriesEpisodeIdentityRow> rows)
        {
            if (rows.Count == 0)
            {
                return 0;
            }

            if (rows.Any(row => row.Status != "verified" && row.Status != "manual" ||
                string.IsNullOrWhiteSpace(row.SuggestedImdbId)) ||
                rows.Select(row => row.SuggestedImdbId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rows.Count)
            {
                throw new InvalidOperationException(
                    "Only distinct verified or explicitly reviewed IMDb episode identities can be applied.");
            }

            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            foreach (var row in rows)
            {
                // Read ALL mutable relationships inside the transaction.
                var episode = connection.QuerySingleOrDefault<Episode>(
                    "SELECT * FROM Episodes WHERE Id = @id AND SeriesId = @seriesId",
                    new { id = row.EpisodeId, seriesId }, transaction);
                if (episode == null ||
                    episode.TvdbId != row.TvdbEpisodeId ||
                    episode.SeasonNumber != row.SeasonNumber ||
                    episode.EpisodeNumber != row.EpisodeNumber ||
                    episode.EpisodeFileId != row.EpisodeFileId ||
                    episode.Monitored != row.Monitored ||
                    !string.Equals(episode.ForeignId ?? "", row.ExistingForeignId ?? "", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Episode {row.EpisodeId} changed after preview; no mappings applied.");
                }

                if (!string.IsNullOrWhiteSpace(episode.ForeignId) &&
                    episode.ForeignId.StartsWith("tt", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Episode {episode.Id} already has IMDb identity; manual reconciliation required.");
                }

                var alreadyUsed = connection.ExecuteScalar<int>(
                    @"SELECT COUNT(*) FROM Episodes WHERE SeriesId = @seriesId
                      AND Id <> @episodeId AND ForeignId = @imdbId",
                    new { seriesId, episodeId = episode.Id, imdbId = row.SuggestedImdbId },
                    transaction);
                if (alreadyUsed > 0)
                {
                    throw new InvalidOperationException("IMDb episode ID is already assigned within this Series.");
                }

                var link = connection.QuerySingleOrDefault<SeriesEpisodeIdentityLink>(
                    "SELECT * FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                    new { id = episode.Id }, transaction);
                if (link?.Decision is "ignored" or "applied")
                {
                    throw new InvalidOperationException(
                        "Episode is already excluded or applied; review refreshed status.");
                }

                var changed = connection.Execute(
                    @"UPDATE Episodes SET ForeignId = @imdbId WHERE Id = @id
                      AND SeriesId = @seriesId AND TvdbId = @tvdbId
                      AND SeasonNumber = @season AND EpisodeNumber = @number
                      AND EpisodeFileId = @fileId AND Monitored = @monitored
                      AND COALESCE(ForeignId, '') = @oldId",
                    new
                    {
                        imdbId = row.SuggestedImdbId,
                        id = episode.Id,
                        seriesId,
                        tvdbId = episode.TvdbId,
                        season = episode.SeasonNumber,
                        number = episode.EpisodeNumber,
                        fileId = episode.EpisodeFileId,
                        monitored = episode.Monitored,
                        oldId = episode.ForeignId ?? ""
                    }, transaction);
                if (changed != 1)
                {
                    throw new InvalidOperationException(
                        "Episode changed during reconciliation; transaction rolled back.");
                }

                connection.Execute(
                    "DELETE FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                    new { id = episode.Id }, transaction);
                connection.Execute(
                    @"INSERT INTO SeriesEpisodeIdentityLinks
                      (EpisodeId, SeriesId, TvdbEpisodeId, ImdbEpisodeId, PreviousForeignId,
                       SeasonNumber, EpisodeNumber, EpisodeFileId, Monitored, Evidence, Decision, UpdatedAtUtc)
                      VALUES (@id, @seriesId, @tvdbId, @imdbId, @oldId, @season, @number,
                      @fileId, @monitored, @evidence, 'applied', @now)",
                    new
                    {
                        id = episode.Id,
                        seriesId,
                        tvdbId = episode.TvdbId,
                        imdbId = row.SuggestedImdbId,
                        oldId = episode.ForeignId,
                        season = episode.SeasonNumber,
                        number = episode.EpisodeNumber,
                        fileId = episode.EpisodeFileId,
                        monitored = episode.Monitored,
                        evidence = row.Evidence ?? "",
                        now = DateTime.UtcNow
                    }, transaction);
                InsertHistory(connection, transaction, episode,
                    row.Status == "manual" ? "manual-applied" : "auto-applied",
                    row.SuggestedImdbId, episode.ForeignId, row.Evidence ?? "");
            }

            transaction.Commit();
            return rows.Count;
        }

        public void Undo(Episode episode)
        {
            using var connection = _database.OpenConnection();
            using var transaction = connection.BeginTransaction();
            var link = connection.QuerySingleOrDefault<SeriesEpisodeIdentityLink>(
                "SELECT * FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                new { id = episode.Id }, transaction);
            var current = connection.QuerySingleOrDefault<Episode>(
                "SELECT * FROM Episodes WHERE Id = @id AND SeriesId = @seriesId",
                new { id = episode.Id, seriesId = episode.SeriesId }, transaction);
            if (current == null ||
                current.SeriesId != episode.SeriesId ||
                current.TvdbId != episode.TvdbId ||
                current.SeasonNumber != episode.SeasonNumber ||
                current.EpisodeNumber != episode.EpisodeNumber ||
                current.EpisodeFileId != episode.EpisodeFileId ||
                current.Monitored != episode.Monitored ||
                !string.Equals(current.ForeignId, episode.ForeignId, StringComparison.OrdinalIgnoreCase) ||
                link?.Decision != "applied" ||
                link.SeriesId != episode.SeriesId ||
                link.TvdbEpisodeId != episode.TvdbId ||
                link.SeasonNumber != episode.SeasonNumber ||
                link.EpisodeNumber != episode.EpisodeNumber ||
                link.EpisodeFileId != episode.EpisodeFileId ||
                link.Monitored != episode.Monitored ||
                !string.Equals(link.ImdbEpisodeId, episode.ForeignId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The applied mapping or episode changed; refuse unsafe undo.");
            }

            var changed = connection.Execute(
                @"UPDATE Episodes SET ForeignId = @oldId
                  WHERE Id = @id AND SeriesId = @seriesId AND ForeignId = @imdbId
                    AND TvdbId = @tvdbId AND SeasonNumber = @season
                    AND EpisodeNumber = @number AND EpisodeFileId = @fileId
                    AND Monitored = @monitored",
                new
                {
                    oldId = link.PreviousForeignId,
                    id = episode.Id,
                    seriesId = episode.SeriesId,
                    imdbId = link.ImdbEpisodeId,
                    tvdbId = episode.TvdbId,
                    season = episode.SeasonNumber,
                    number = episode.EpisodeNumber,
                    fileId = episode.EpisodeFileId,
                    monitored = episode.Monitored
                }, transaction);
            if (changed != 1)
            {
                throw new InvalidOperationException(
                    "Episode changed during undo; transaction rolled back.");
            }

            connection.Execute(
                "DELETE FROM SeriesEpisodeIdentityLinks WHERE EpisodeId = @id",
                new { id = episode.Id }, transaction);
            InsertHistory(connection, transaction, episode, "undone",
                link.ImdbEpisodeId, link.PreviousForeignId, "Operator undo");
            transaction.Commit();
        }

        private static void InsertHistory(
            System.Data.Common.DbConnection connection,
            System.Data.Common.DbTransaction transaction,
            Episode episode,
            string action,
            string imdbId,
            string previousId,
            string evidence)
        {
            connection.Execute(
                @"INSERT INTO SeriesEpisodeIdentityHistory
                  (EpisodeId, SeriesId, Action, ImdbEpisodeId, PreviousForeignId,
                   SeasonNumber, EpisodeNumber, EpisodeFileId, Evidence, RecordedAtUtc)
                  VALUES (@id, @seriesId, @action, @imdbId, @previousId,
                  @season, @number, @fileId, @evidence, @now)",
                new
                {
                    id = episode.Id,
                    seriesId = episode.SeriesId,
                    action,
                    imdbId,
                    previousId,
                    season = episode.SeasonNumber,
                    number = episode.EpisodeNumber,
                    fileId = episode.EpisodeFileId,
                    evidence,
                    now = DateTime.UtcNow
                }, transaction);
        }
    }
}
