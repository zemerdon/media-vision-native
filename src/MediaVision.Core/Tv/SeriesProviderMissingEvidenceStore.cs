using System;
using System.Data;
using Dapper;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Tv
{
    public sealed class SeriesProviderMissingEvidence
    {
        public int SeriesId { get; set; }
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public long FirstObservedUtcTicks { get; set; }
        public long LastObservedUtcTicks { get; set; }
        public int Observations { get; set; }
    }

    public interface ISeriesProviderMissingEvidenceStore
    {
        bool ObserveVerifiedMissing(int seriesId, int tvdbId, string imdbId);
        void Clear(int seriesId);
    }

    /// <summary>
    /// A transient 404 is not delisting evidence. Only independent, successful
    /// empty TVDb IMDb-ID searches paired with a validated IMDb owner can
    /// invoke ObserveVerifiedMissing. Three observations spanning two days
    /// are needed to initiate a strictly identity-only source conversion.
    /// </summary>
    public sealed class SeriesProviderMissingEvidenceStore : ISeriesProviderMissingEvidenceStore
    {
        private readonly IMainDatabase _database;

        public SeriesProviderMissingEvidenceStore(IMainDatabase database)
        {
            _database = database;
        }

        public bool ObserveVerifiedMissing(int seriesId, int tvdbId, string imdbId)
        {
            if (seriesId <= 0 || tvdbId <= 0 ||
                Parser.Parser.NormalizeImdbId(imdbId) != imdbId)
            {
                throw new ArgumentException("Verified Series provider identities are required.");
            }

            var now = DateTime.UtcNow;
            var nowTicks = now.Ticks;
            using var db = _database.OpenConnection();
            using var transaction = db.BeginTransaction(IsolationLevel.Serializable);

            var previous = db.QuerySingleOrDefault<SeriesProviderMissingEvidence>(
                @"SELECT SeriesId, TvdbId, ImdbId, FirstObservedUtcTicks,
                         LastObservedUtcTicks, Observations
                  FROM SeriesProviderMissingEvidence WHERE SeriesId = @seriesId",
                new { seriesId },
                transaction);

            var sameOwner = previous != null &&
                previous.TvdbId == tvdbId &&
                string.Equals(previous.ImdbId, imdbId, StringComparison.Ordinal);
            var firstTicks = sameOwner ? previous.FirstObservedUtcTicks : nowTicks;
            var count = sameOwner ? previous.Observations : 1;

            if (sameOwner &&
                nowTicks - previous.LastObservedUtcTicks >= TimeSpan.FromHours(18).Ticks)
            {
                count = Math.Min(3, count + 1);
            }

            db.Execute(
                @"INSERT INTO SeriesProviderMissingEvidence
                  (SeriesId, TvdbId, ImdbId, FirstObservedUtcTicks, LastObservedUtcTicks, Observations)
                  VALUES (@seriesId, @tvdbId, @imdbId, @firstTicks, @nowTicks, @count)
                  ON CONFLICT (SeriesId) DO UPDATE SET
                    TvdbId=excluded.TvdbId, ImdbId=excluded.ImdbId,
                    FirstObservedUtcTicks=excluded.FirstObservedUtcTicks,
                    LastObservedUtcTicks=excluded.LastObservedUtcTicks,
                    Observations=excluded.Observations",
                new { seriesId, tvdbId, imdbId, firstTicks, nowTicks, count },
                transaction);
            transaction.Commit();

            return MeetsFailoverThreshold(
                new DateTime(firstTicks, DateTimeKind.Utc),
                now,
                count);
        }

        public static bool MeetsFailoverThreshold(DateTime first, DateTime latest, int count)
        {
            return count >= 3 && latest - first >= TimeSpan.FromHours(48);
        }

        public void Clear(int seriesId)
        {
            if (seriesId <= 0)
            {
                return;
            }

            using var db = _database.OpenConnection();
            db.Execute(
                "DELETE FROM SeriesProviderMissingEvidence WHERE SeriesId = @seriesId",
                new { seriesId });
        }
    }
}
