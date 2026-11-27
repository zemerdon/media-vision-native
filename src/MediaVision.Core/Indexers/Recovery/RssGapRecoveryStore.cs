#pragma warning disable SA1117, SA1515
using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Indexers.Recovery
{
    public class RssGapRecoveryRecord
    {
        public int Id { get; set; }
        public int IndexerId { get; set; }
        public string IndexerName { get; set; }
        public DateTime GapStartUtc { get; set; }
        public DateTime GapEndUtc { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public string Status { get; set; }
        public int Searched { get; set; }
        public int Found { get; set; }
        public int Queued { get; set; }
        public string Error { get; set; }
    }

    public interface IRssGapRecoveryStore
    {
        int? TryBegin(bool movie, int indexerId, string indexerName, DateTime start, DateTime end, int cooldownMinutes);
        void Finish(bool movie, int id, string status, int searched, int found, int queued, string error);
        List<RssGapRecoveryRecord> Recent(bool movie, int limit = 20);
    }

    public class RssGapRecoveryStore : IRssGapRecoveryStore
    {
        private readonly IMainDatabase _database;
        // A process-wide lock protects the manager-wide cooldown when more
        // than one indexer publishes a gap at nearly the same moment.
        private static readonly object _seriesMutex = new object();
        private static readonly object _movieMutex = new object();

        public RssGapRecoveryStore(IMainDatabase database)
        {
            _database = database;
        }

        private static string Table(bool movie)
        {
            // Never accept a table name from a caller, browser, or persisted row.
            return movie ? "MovieRssGapRecoveries" : "SeriesRssGapRecoveries";
        }

        public int? TryBegin(bool movie, int indexerId, string indexerName, DateTime start, DateTime end, int cooldownMinutes)
        {
            if (indexerId <= 0 || start >= end || cooldownMinutes < 15 || cooldownMinutes > 1440)
            {
                return null;
            }

            var table = Table(movie);
            lock (movie ? _movieMutex : _seriesMutex)
            {
                using var conn = _database.OpenConnection();
                using var transaction = conn.BeginTransaction();
                var now = DateTime.UtcNow;
                // A process crash cannot leave a permanently active recovery.
                conn.Execute($"UPDATE {table} SET Status = 'interrupted', FinishedAtUtc = @now " +
                             "WHERE Status = 'running' AND StartedAtUtc < @stale",
                    new { now, stale = now.AddHours(-2) }, transaction);

                var existing = conn.ExecuteScalar<int>(
                    $"SELECT count(*) FROM {table} " +
                    "WHERE IndexerId = @indexerId AND GapStartUtc = @start AND GapEndUtc = @end",
                    new { indexerId, start, end }, transaction);
                var recent = conn.ExecuteScalar<int>(
                    $"SELECT count(*) FROM {table} WHERE StartedAtUtc >= @after",
                    new { after = now.AddMinutes(-cooldownMinutes) }, transaction);
                if (existing != 0 || recent != 0)
                {
                    transaction.Commit();
                    return null;
                }

                var sql = $"INSERT INTO {table} (IndexerId, IndexerName, GapStartUtc, GapEndUtc, " +
                          "StartedAtUtc, Status, Searched, Found, Queued, Error) " +
                          "VALUES (@indexerId, @name, @start, @end, @now, 'running', 0, 0, 0, '')";
                var values = new
                {
                    indexerId,
                    name = (indexerName ?? "").Substring(0, Math.Min(200, (indexerName ?? "").Length)),
                    start,
                    end,
                    now
                };
                int id;
                if (_database.DatabaseType == DatabaseType.PostgreSQL)
                {
                    id = conn.ExecuteScalar<int>(sql + " RETURNING Id", values, transaction);
                }
                else
                {
                    conn.Execute(sql, values, transaction);
                    id = conn.ExecuteScalar<int>("SELECT last_insert_rowid()", transaction: transaction);
                }

                transaction.Commit();
                return id;
            }
        }

        public void Finish(bool movie, int id, string status, int searched, int found, int queued, string error)
        {
            if (id <= 0 || status is not ("completed" or "failed"))
            {
                throw new ArgumentException("Invalid RSS recovery completion.");
            }

            using var conn = _database.OpenConnection();
            conn.Execute($"UPDATE {Table(movie)} SET Status=@status, FinishedAtUtc=@now, " +
                         "Searched=@searched, Found=@found, Queued=@queued, Error=@error " +
                         "WHERE Id=@id AND Status='running'",
                new
                {
                    id,
                    status,
                    now = DateTime.UtcNow,
                    searched = Math.Max(0, searched),
                    found = Math.Max(0, found),
                    queued = Math.Max(0, queued),
                    error = (error ?? "").Substring(0, Math.Min(500, (error ?? "").Length))
                });
        }

        public List<RssGapRecoveryRecord> Recent(bool movie, int limit = 20)
        {
            limit = Math.Clamp(limit, 1, 100);
            using var conn = _database.OpenConnection();
            return conn.Query<RssGapRecoveryRecord>(
                $"SELECT * FROM {Table(movie)} ORDER BY StartedAtUtc DESC, Id DESC LIMIT @limit",
                new { limit }).ToList();
        }
    }
}
