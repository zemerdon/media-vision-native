using System;
using System.Collections.Generic;
using Dapper;
using MediaVision.Core.Datastore;
using MediaVision.Core.MetadataSource;

namespace MediaVision.Core.Tv
{
    public sealed class SeriesMetadataTitleReviewRow
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
        public int TvdbId { get; set; }
        public string Status { get; set; }
        public string Reason { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public sealed class SeriesMetadataVerifiedTitleMapping
    {
        public int SeriesId { get; set; }
        public string ImdbId { get; set; }
        public int TvdbId { get; set; }
        public string LocalTitle { get; set; }
        public string ImdbTitle { get; set; }
        public string TvdbTitle { get; set; }
        public int ImdbYear { get; set; }
        public int TvdbYear { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public interface ISeriesMetadataTitleReviewStore
    {
        List<SeriesMetadataTitleReviewRow> List(SeriesMetadataSource targetSource);
        void Record(int seriesId, SeriesMetadataSource targetSource, string status, string reason);
        void Resolve(int seriesId, SeriesMetadataSource targetSource);
        SeriesMetadataVerifiedTitleMapping GetApproved(int seriesId);
        void SaveApproved(SeriesMetadataVerifiedTitleMapping mapping);
        void RemoveApproved(int seriesId, string imdbId, int tvdbId);
    }

    // Persistent Series-only review state, with no cross-manager or API
    // database fallback. GETs never scan providers or change rows.
    public sealed class SeriesMetadataTitleReviewStore : ISeriesMetadataTitleReviewStore
    {
        private readonly IMainDatabase _database;

        public SeriesMetadataTitleReviewStore(IMainDatabase database)
        {
            _database = database;
        }

        public List<SeriesMetadataTitleReviewRow> List(SeriesMetadataSource targetSource)
        {
            using var db = _database.OpenConnection();
            return db.Query<SeriesMetadataTitleReviewRow>(
                @"SELECT queue.SeriesId, series.Title, series.Year,
                         series.ImdbId, series.TvdbId, queue.Status,
                         queue.Reason, queue.UpdatedAtUtc
                  FROM SeriesMetadataTitleReviewQueue queue
                  INNER JOIN Series series ON series.Id = queue.SeriesId
                  WHERE queue.TargetSource = @targetSource
                    AND series.MetadataSource <> @targetSource
                  ORDER BY queue.UpdatedAtUtc DESC, queue.SeriesId",
                new { targetSource = (int)targetSource }).AsList();
        }

        public void Record(int seriesId, SeriesMetadataSource targetSource, string status, string reason)
        {
            if (seriesId <= 0 || (targetSource != SeriesMetadataSource.Tvdb &&
                targetSource != SeriesMetadataSource.Imdb) ||
                (status != "blocked" && status != "uncertain"))
            {
                throw new ArgumentException("Only valid Series review outcomes can be recorded.");
            }

            using var db = _database.OpenConnection();
            db.Execute(
                @"INSERT INTO SeriesMetadataTitleReviewQueue
                  (SeriesId, TargetSource, Status, Reason, UpdatedAtUtc)
                  VALUES (@seriesId, @targetSource, @status, @reason, @updatedAtUtc)
                  ON CONFLICT (SeriesId, TargetSource) DO UPDATE SET
                    Status=excluded.Status, Reason=excluded.Reason,
                    UpdatedAtUtc=excluded.UpdatedAtUtc",
                new
                {
                    seriesId,
                    targetSource = (int)targetSource,
                    status,
                    reason = (reason ?? "Identity not verified").Length > 1500 ?
                        reason[..1500] : reason ?? "Identity not verified",
                    updatedAtUtc = DateTime.UtcNow
                });
        }

        public void Resolve(int seriesId, SeriesMetadataSource targetSource)
        {
            using var db = _database.OpenConnection();
            db.Execute(
                @"DELETE FROM SeriesMetadataTitleReviewQueue
                  WHERE SeriesId = @seriesId AND TargetSource = @targetSource",
                new { seriesId, targetSource = (int)targetSource });
        }

        public SeriesMetadataVerifiedTitleMapping GetApproved(int seriesId)
        {
            if (seriesId <= 0)
            {
                return null;
            }

            using var db = _database.OpenConnection();
            return db.QuerySingleOrDefault<SeriesMetadataVerifiedTitleMapping>(
                @"SELECT SeriesId, ImdbId, TvdbId, LocalTitle,
                         ImdbTitle, TvdbTitle, ImdbYear, TvdbYear, UpdatedAtUtc
                  FROM SeriesMetadataTitleVerifiedMappings WHERE SeriesId = @seriesId",
                new { seriesId });
        }

        public void SaveApproved(SeriesMetadataVerifiedTitleMapping mapping)
        {
            if (mapping == null || mapping.SeriesId <= 0 || mapping.TvdbId <= 0 ||
                string.IsNullOrWhiteSpace(mapping.ImdbId) ||
                string.IsNullOrWhiteSpace(mapping.LocalTitle) ||
                string.IsNullOrWhiteSpace(mapping.ImdbTitle) ||
                string.IsNullOrWhiteSpace(mapping.TvdbTitle))
            {
                throw new InvalidOperationException("Incomplete provider identity cannot be reconciled.");
            }

            using var db = _database.OpenConnection();
            using var transaction = db.BeginTransaction();
            db.Execute(
                @"DELETE FROM SeriesMetadataTitleVerifiedMappings
                  WHERE NOT EXISTS (SELECT 1 FROM Series
                    WHERE Series.Id = SeriesMetadataTitleVerifiedMappings.SeriesId)",
                transaction: transaction);
            var collision = db.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM SeriesMetadataTitleVerifiedMappings
                  WHERE TvdbId = @TvdbId AND SeriesId <> @SeriesId",
                mapping,
                transaction);
            if (collision > 0)
            {
                throw new InvalidOperationException(
                    "That TVDb identity has already been reconciled with another Series.");
            }

            db.Execute(
                @"INSERT INTO SeriesMetadataTitleVerifiedMappings
                  (SeriesId, ImdbId, TvdbId, LocalTitle,
                   ImdbTitle, TvdbTitle, ImdbYear, TvdbYear, UpdatedAtUtc)
                  VALUES (@SeriesId, @ImdbId, @TvdbId, @LocalTitle,
                   @ImdbTitle, @TvdbTitle, @ImdbYear, @TvdbYear, @UpdatedAtUtc)
                  ON CONFLICT (SeriesId) DO UPDATE SET
                   ImdbId=excluded.ImdbId, TvdbId=excluded.TvdbId,
                   LocalTitle=excluded.LocalTitle, ImdbTitle=excluded.ImdbTitle,
                   TvdbTitle=excluded.TvdbTitle, ImdbYear=excluded.ImdbYear,
                   TvdbYear=excluded.TvdbYear, UpdatedAtUtc=excluded.UpdatedAtUtc",
                mapping,
                transaction);
            transaction.Commit();
        }

        public void RemoveApproved(int seriesId, string imdbId, int tvdbId)
        {
            using var db = _database.OpenConnection();
            db.Execute(
                @"DELETE FROM SeriesMetadataTitleVerifiedMappings
                  WHERE SeriesId = @seriesId AND ImdbId = @imdbId AND TvdbId = @tvdbId",
                new { seriesId, imdbId, tvdbId });
        }
    }
}
