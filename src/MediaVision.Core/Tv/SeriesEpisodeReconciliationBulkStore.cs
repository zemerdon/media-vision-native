#pragma warning disable SA1117, SA1408, SA1513
using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Tv
{
    public class SeriesEpisodeReconciliationRun
    {
        public int Id { get; set; }
        public string Phase { get; set; }
        public string Status { get; set; }
        public bool StopRequested { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public string Error { get; set; }
    }

    public class SeriesEpisodeReconciliationItem
    {
        public int RunId { get; set; }
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public string Status { get; set; }
        public int LegacyEpisodes { get; set; }
        public int Verified { get; set; }
        public int Review { get; set; }
        public int Unmatched { get; set; }
        public int Excluded { get; set; }
        public int Applied { get; set; }
        public string VerificationToken { get; set; }
        public string Reason { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class SeriesEpisodeReconciliationBulkProgress
    {
        public int RunId { get; set; }
        public string Phase { get; set; } = "scan";
        public string Status { get; set; } = "idle";
        public bool StopRequested { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
        public string Error { get; set; }
        public int TotalSeries { get; set; }
        public int ScannedSeries { get; set; }
        public int PendingSeries { get; set; }
        public int VerifiedSeries { get; set; }
        public int AttentionSeries { get; set; }
        public int ReadyToApplyEpisodes { get; set; }
        public int ReviewSeries { get; set; }
        public int UnmatchedSeries { get; set; }
        public int ExcludedSeries { get; set; }
        public int CompletedSeries { get; set; }
        public int FailedSeries { get; set; }
        public int BlockedSeries { get; set; }
        public int StaleSeries { get; set; }
        public int VerifiedEpisodes { get; set; }
        public int ReviewEpisodes { get; set; }
        public int UnmatchedEpisodes { get; set; }
        public int ExcludedEpisodes { get; set; }
        public int AppliedEpisodes { get; set; }
    }

    public interface ISeriesEpisodeReconciliationBulkStore
    {
        void RecoverInterrupted();
        void QueueCompletedForRescan(int runId);
        void Fail(int runId, string phase, string error);
        SeriesEpisodeReconciliationRun LatestRun();
        SeriesEpisodeReconciliationRun GetRun(int runId);
        int CreateRun(IReadOnlyList<SeriesEpisodeIdentitySummary> inventory);
        void Transition(int runId, string phase, string status);
        void Stop(int runId);
        bool StopRequested(int runId);
        List<SeriesEpisodeReconciliationItem> PendingScan(int runId);
        List<SeriesEpisodeReconciliationItem> PendingApply(int runId);
        void SaveScan(SeriesEpisodeReconciliationItem item);
        void SaveApply(SeriesEpisodeReconciliationItem item);
        void RetryUnresolved(int runId);
        SeriesEpisodeReconciliationBulkProgress Progress(int runId);
        List<SeriesEpisodeReconciliationItem> Results(int runId, string filter, int page, int pageSize);
    }

    public class SeriesEpisodeReconciliationBulkStore : ISeriesEpisodeReconciliationBulkStore
    {
        private readonly IMainDatabase _database;

        public SeriesEpisodeReconciliationBulkStore(IMainDatabase database)
        {
            _database = database;
        }

        public void RecoverInterrupted()
        {
            using var conn = _database.OpenConnection();
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns
                  SET Status = 'paused', StopRequested = 0, UpdatedAtUtc = @now
                  WHERE Status = 'running'",
                new { now = DateTime.UtcNow });
        }

        public void QueueCompletedForRescan(int runId)
        {
            using var conn = _database.OpenConnection();
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationItems
                  SET Status = 'queued', VerificationToken = '', Verified = 0,
                      Review = 0, Unmatched = 0, Reason = '', UpdatedAtUtc = @now
                  WHERE RunId = @runId AND Status = 'completed'",
                new { runId, now = DateTime.UtcNow });
        }

        public void Fail(int runId, string phase, string error)
        {
            using var conn = _database.OpenConnection();
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns
                  SET Status = 'failed', Phase = @phase, Error = @error,
                      StopRequested = 0, UpdatedAtUtc = @now
                  WHERE Id = @runId",
                new { runId, phase, error, now = DateTime.UtcNow });
        }

        public SeriesEpisodeReconciliationRun LatestRun()
        {
            using var conn = _database.OpenConnection();
            return conn.QueryFirstOrDefault<SeriesEpisodeReconciliationRun>(
                "SELECT * FROM SeriesEpisodeReconciliationRuns ORDER BY Id DESC LIMIT 1");
        }

        public SeriesEpisodeReconciliationRun GetRun(int runId)
        {
            using var conn = _database.OpenConnection();
            return conn.QuerySingleOrDefault<SeriesEpisodeReconciliationRun>(
                "SELECT * FROM SeriesEpisodeReconciliationRuns WHERE Id = @runId",
                new { runId });
        }

        public int CreateRun(IReadOnlyList<SeriesEpisodeIdentitySummary> inventory)
        {
            if (inventory == null || inventory.Count == 0)
            {
                throw new InvalidOperationException(
                    "No imported Series were found. Bulk reconciliation was not started.");
            }

            using var conn = _database.OpenConnection();
            using var transaction = conn.BeginTransaction();
            var now = DateTime.UtcNow;
            var sql = @"INSERT INTO SeriesEpisodeReconciliationRuns
                        (Phase, Status, StopRequested, CreatedAtUtc, UpdatedAtUtc, Error)
                        VALUES ('scan', 'paused', 0, @now, @now, '')";
            int id;
            if (_database.DatabaseType == DatabaseType.PostgreSQL)
            {
                id = conn.ExecuteScalar<int>(sql + " RETURNING Id", new { now }, transaction);
            }
            else
            {
                conn.Execute(sql, new { now }, transaction);
                id = conn.ExecuteScalar<int>("SELECT last_insert_rowid()", transaction: transaction);
            }

            foreach (var item in inventory)
            {
                var status = item.Excluded ? "excluded" :
                    item.LegacyEpisodes > 0 && item.AppliedMappings >= item.LegacyEpisodes
                        ? "completed" : "queued";
                conn.Execute(
                    @"INSERT INTO SeriesEpisodeReconciliationItems
                      (RunId, SeriesId, Title, Status, LegacyEpisodes, Verified, Review,
                       Unmatched, Excluded, Applied, VerificationToken, Reason, UpdatedAtUtc)
                      VALUES (@id, @seriesId, @title, @status, @legacy, 0, 0, 0,
                              @excluded, @applied, '', '', @now)",
                    new
                    {
                        id,
                        seriesId = item.SeriesId,
                        title = item.Title ?? "",
                        status,
                        legacy = item.LegacyEpisodes,
                        excluded = item.Excluded ? item.LegacyEpisodes : 0,
                        applied = item.AppliedMappings,
                        now
                    }, transaction);
            }

            transaction.Commit();
            return id;
        }

        public void Transition(int runId, string phase, string status)
        {
            if (phase is not ("scan" or "apply") ||
                status is not ("running" or "paused" or "completed" or "failed"))
            {
                throw new InvalidOperationException("Invalid Series reconciliation job transition.");
            }

            using var conn = _database.OpenConnection();
            var changed = conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns
                  SET Phase = @phase, Status = @status, StopRequested = 0,
                      UpdatedAtUtc = @now,
                      FinishedAtUtc = @finished
                  WHERE Id = @runId",
                new
                {
                    runId,
                    phase,
                    status,
                    now = DateTime.UtcNow,
                    finished = status == "completed" ? (DateTime?)DateTime.UtcNow : null
                });
            if (changed != 1)
            {
                throw new InvalidOperationException("Series reconciliation run not found.");
            }
        }

        public void Stop(int runId)
        {
            using var conn = _database.OpenConnection();
            var changed = conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns
                  SET StopRequested = 1, UpdatedAtUtc = @now
                  WHERE Id = @runId AND Status = 'running'",
                new { runId, now = DateTime.UtcNow });
            if (changed != 1)
            {
                throw new InvalidOperationException("No active Series reconciliation job to stop.");
            }
        }

        public bool StopRequested(int runId)
        {
            using var conn = _database.OpenConnection();
            return conn.ExecuteScalar<bool>(
                @"SELECT StopRequested FROM SeriesEpisodeReconciliationRuns
                  WHERE Id = @runId",
                new { runId });
        }

        public List<SeriesEpisodeReconciliationItem> PendingScan(int runId)
        {
            using var conn = _database.OpenConnection();
            return conn.Query<SeriesEpisodeReconciliationItem>(
                @"SELECT * FROM SeriesEpisodeReconciliationItems
                  WHERE RunId = @runId AND Status = 'queued'
                  ORDER BY SeriesId",
                new { runId }).ToList();
        }

        public List<SeriesEpisodeReconciliationItem> PendingApply(int runId)
        {
            using var conn = _database.OpenConnection();
            return conn.Query<SeriesEpisodeReconciliationItem>(
                @"SELECT * FROM SeriesEpisodeReconciliationItems
                  WHERE RunId = @runId AND Verified > 0 AND
                  Status IN ('verified', 'review', 'unmatched')
                  ORDER BY SeriesId",
                new { runId }).ToList();
        }

        public void SaveScan(SeriesEpisodeReconciliationItem item)
        {
            using var conn = _database.OpenConnection();
            var changed = conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationItems
                  SET Status = @Status, LegacyEpisodes = @LegacyEpisodes,
                      Verified = @Verified, Review = @Review,
                      Unmatched = @Unmatched, Excluded = @Excluded,
                      Applied = @Applied, VerificationToken = @VerificationToken,
                      Reason = @Reason, UpdatedAtUtc = @now
                  WHERE RunId = @RunId AND SeriesId = @SeriesId
                    AND Status = 'queued'",
                new
                {
                    item.RunId,
                    item.SeriesId,
                    item.Status,
                    item.LegacyEpisodes,
                    item.Verified,
                    item.Review,
                    item.Unmatched,
                    item.Excluded,
                    item.Applied,
                    VerificationToken = item.VerificationToken ?? "",
                    Reason = item.Reason ?? "",
                    now = DateTime.UtcNow
                });
            if (changed != 1)
            {
                throw new InvalidOperationException("Series scan checkpoint is stale.");
            }

            Touch(item.RunId);
        }

        public void SaveApply(SeriesEpisodeReconciliationItem item)
        {
            using var conn = _database.OpenConnection();
            var changed = conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationItems
                  SET Status = @Status, Verified = @Verified,
                      Review = @Review, Unmatched = @Unmatched,
                      Excluded = @Excluded, Applied = @Applied,
                      VerificationToken = @VerificationToken,
                      Reason = @Reason, UpdatedAtUtc = @now
                  WHERE RunId = @RunId AND SeriesId = @SeriesId",
                new
                {
                    item.RunId,
                    item.SeriesId,
                    item.Status,
                    item.Verified,
                    item.Review,
                    item.Unmatched,
                    item.Excluded,
                    item.Applied,
                    VerificationToken = item.VerificationToken ?? "",
                    Reason = item.Reason ?? "",
                    now = DateTime.UtcNow
                });
            if (changed != 1)
            {
                throw new InvalidOperationException("Series apply checkpoint is missing.");
            }

            Touch(item.RunId);
        }

        public void RetryUnresolved(int runId)
        {
            using var conn = _database.OpenConnection();
            using var transaction = conn.BeginTransaction();
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationItems
                  SET Status = 'queued', VerificationToken = '',
                      Verified = 0, Review = 0, Unmatched = 0, Reason = '',
                      UpdatedAtUtc = @now
                  WHERE RunId = @runId AND
                  Status IN ('review', 'unmatched', 'blocked', 'failed', 'stale')",
                new { runId, now = DateTime.UtcNow }, transaction);
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns
                  SET Phase = 'scan', Status = 'paused', StopRequested = 0,
                      FinishedAtUtc = NULL, UpdatedAtUtc = @now WHERE Id = @runId",
                new { runId, now = DateTime.UtcNow }, transaction);
            transaction.Commit();
        }

        public List<SeriesEpisodeReconciliationItem> Results(
            int runId, string filter, int page, int pageSize)
        {
            var allowed = new[]
            {
                "all", "exceptions", "verified", "review", "unmatched",
                "blocked", "failed", "stale", "excluded", "completed", "queued"
            };
            if (!allowed.Contains(filter))
            {
                throw new InvalidOperationException("Unknown Series reconciliation result filter.");
            }

            if (page < 1 || pageSize < 1 || pageSize > 200)
            {
                throw new InvalidOperationException("Invalid reconciliation result page.");
            }

            var predicate = filter == "all" ? "" :
                filter == "exceptions"
                    ? " AND Status IN ('review', 'unmatched', 'blocked', 'failed', 'stale')"
                    : filter == "verified" ? " AND Verified > 0" :
                      filter == "review" ? " AND Review > 0" :
                      filter == "unmatched" ? " AND Unmatched > 0" :
                      " AND Status = @filter";
            using var conn = _database.OpenConnection();
            return conn.Query<SeriesEpisodeReconciliationItem>(
                @"SELECT * FROM SeriesEpisodeReconciliationItems
                  WHERE RunId = @runId" + predicate +
                " ORDER BY Title, SeriesId LIMIT @pageSize OFFSET @offset",
                new { runId, filter, pageSize, offset = (page - 1) * pageSize }).ToList();
        }

        public SeriesEpisodeReconciliationBulkProgress Progress(int runId)
        {
            var run = GetRun(runId);
            if (run == null)
            {
                return new SeriesEpisodeReconciliationBulkProgress();
            }

            using var conn = _database.OpenConnection();
            var rows = conn.Query<SeriesEpisodeReconciliationItem>(
                "SELECT * FROM SeriesEpisodeReconciliationItems WHERE RunId = @runId",
                new { runId }).ToList();
            return new SeriesEpisodeReconciliationBulkProgress
            {
                RunId = run.Id,
                Phase = run.Phase,
                Status = run.Status,
                StopRequested = run.StopRequested,
                UpdatedAtUtc = run.UpdatedAtUtc,
                Error = run.Error,
                TotalSeries = rows.Count,
                PendingSeries = rows.Count(item => item.Status == "queued"),
                ScannedSeries = rows.Count(item => item.Status != "queued"),
                VerifiedSeries = rows.Count(item => item.Verified > 0),
                AttentionSeries = rows.Count(item => item.Status is
                    "review" or "unmatched" or "blocked" or "failed" or "stale"),
                ReadyToApplyEpisodes = rows.Where(item => item.Status is
                    "verified" or "review" or "unmatched")
                    .Sum(item => item.Verified),
                ReviewSeries = rows.Count(item => item.Review > 0),
                UnmatchedSeries = rows.Count(item => item.Unmatched > 0),
                ExcludedSeries = rows.Count(item => item.Status == "excluded"),
                CompletedSeries = rows.Count(item => item.Status == "completed"),
                FailedSeries = rows.Count(item => item.Status == "failed"),
                BlockedSeries = rows.Count(item => item.Status == "blocked"),
                StaleSeries = rows.Count(item => item.Status == "stale"),
                VerifiedEpisodes = rows.Sum(item => item.Verified),
                ReviewEpisodes = rows.Sum(item => item.Review),
                UnmatchedEpisodes = rows.Sum(item => item.Unmatched),
                ExcludedEpisodes = rows.Sum(item => item.Excluded),
                AppliedEpisodes = rows.Sum(item => item.Applied)
            };
        }

        private void Touch(int runId)
        {
            using var conn = _database.OpenConnection();
            conn.Execute(
                @"UPDATE SeriesEpisodeReconciliationRuns SET UpdatedAtUtc = @now
                  WHERE Id = @runId",
                new { runId, now = DateTime.UtcNow });
        }
    }
}
