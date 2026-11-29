using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Dapper;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Tv
{
    public interface ISeriesRepository : IBasicRepository<Series>
    {
        bool SeriesPathExists(string path);
        Series FindByTitle(string cleanTitle);
        Series FindByTitle(string cleanTitle, int year);
        List<Series> FindByTitleInexact(string cleanTitle);
        Series FindByTvdbId(int tvdbId);
        Series FindByTvRageId(int tvRageId);
        Series FindByImdbId(string imdbId);
        Series FindByPath(string path);
        bool TryChangeMetadataSource(Series original, MetadataSource.SeriesMetadataSource target, int targetTvdbId, List<Episode> expectedEpisodes);

        // A trusted TVDb-owned Series may gain a validated auxiliary IMDb
        // identity without changing metadata ownership, episodes or media.
        bool TryLinkImdbIdentity(Series original, string newId);
        Dictionary<int, int> AllSeriesTvdbIds();
        Dictionary<int, string> AllSeriesPaths();
        Dictionary<int, List<int>> AllSeriesTags();
        Dictionary<int, int> AllSeriesQualityProfiles();
    }

    public class SeriesRepository : BasicRepository<Series>, ISeriesRepository
    {
        public SeriesRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public bool SeriesPathExists(string path)
        {
            return Query(c => c.Path == path).Any();
        }

        public Series FindByTitle(string cleanTitle)
        {
            cleanTitle = cleanTitle.ToLowerInvariant();

            var series = Query(s => s.CleanTitle == cleanTitle)
                                        .ToList();

            return ReturnSingleSeriesOrThrow(series);
        }

        public Series FindByTitle(string cleanTitle, int year)
        {
            cleanTitle = cleanTitle.ToLowerInvariant();

            var series = Query(s => s.CleanTitle == cleanTitle && s.Year == year).ToList();

            return ReturnSingleSeriesOrThrow(series);
        }

        public List<Series> FindByTitleInexact(string cleanTitle)
        {
            var builder = Builder().Where($"instr(@cleanTitle, \"Series\".\"CleanTitle\")", new { cleanTitle = cleanTitle });

            if (_database.DatabaseType == DatabaseType.PostgreSQL)
            {
                builder = Builder().Where($"(strpos(@cleanTitle, \"Series\".\"CleanTitle\") > 0)", new { cleanTitle = cleanTitle });
            }

            return Query(builder).ToList();
        }

        public Series FindByTvdbId(int tvdbId)
        {
            return Query(s => s.TvdbId == tvdbId).SingleOrDefault();
        }

        public Series FindByTvRageId(int tvRageId)
        {
            return Query(s => s.TvRageId == tvRageId).SingleOrDefault();
        }

        public Series FindByImdbId(string imdbId)
        {
            return Query(s => s.ImdbId == imdbId).SingleOrDefault();
        }

        public Series FindByPath(string path)
        {
            return Query(s => s.Path == path)
                        .FirstOrDefault();
        }

        // Only the previously empty SECONDARY IMDb ID may be written.
        // Compare source identity/settings atomically and reject any duplicate
        // IMDb ownership inside the same database statement.
        public bool TryLinkImdbIdentity(Series original, string newId)
        {
            const string sql = """
                UPDATE "Series"
                   SET "ImdbId" = @newId
                 WHERE "Id" = @id
                   AND COALESCE("ImdbId", '') = ''
                   AND "MetadataSource" = @tvdbSource
                   AND "TvdbId" = @oldTvdbId
                   AND "Title" = @oldTitle
                   AND COALESCE("Year", 0) = @oldYear
                   AND COALESCE("Path", '') = @oldPath
                   AND "Monitored" = @oldMonitored
                   AND COALESCE("QualityProfileId", 0) = @oldQualityProfileId
                   AND NOT EXISTS
                   (
                       SELECT 1
                         FROM "Series" other
                        WHERE other."Id" <> @id
                          AND lower(other."ImdbId") = lower(@newId)
                   )
                """;

            using var conn = _database.OpenConnection();
            var changed = conn.Execute(sql, new
            {
                id = original.Id,
                newId,
                tvdbSource = (int)MetadataSource.SeriesMetadataSource.Tvdb,
                oldTvdbId = original.TvdbId,
                oldTitle = original.Title,
                oldYear = original.Year,
                oldPath = original.Path ?? string.Empty,
                oldMonitored = original.Monitored,
                oldQualityProfileId = original.QualityProfileId
            });

            if (changed != 1)
            {
                return false;
            }

            original.ImdbId = newId;
            ModelUpdated(original);
            return true;
        }

        // Optimistic compare-and-swap protects a verified ownership change
        // from overwriting a concurrent Series update. Only the two ownership
        // fields may be written; paths, monitoring, episode/file links and
        // all unrelated manager state are never part of the SET clause.
        public bool TryChangeMetadataSource(Series original, MetadataSource.SeriesMetadataSource target, int targetTvdbId, List<Episode> expectedEpisodes)
        {
            const string sql = """
                UPDATE "Series"
                   SET "MetadataSource" = @targetSource,
                       "TvdbId" = @targetTvdbId
                 WHERE "Id" = @seriesId
                   AND "MetadataSource" = @expectedSource
                   AND "TvdbId" = @expectedTvdbId
                   AND COALESCE("ImdbId", '') = @expectedImdbId
                   AND "Title" = @expectedTitle
                   AND COALESCE("Year", 0) = @expectedYear
                   AND "Path" = @expectedPath
                   AND "Monitored" = @expectedMonitored
                   AND COALESCE("QualityProfileId", 0) = @expectedQualityProfileId
                """;

            // The original preview and the pre-apply recheck happen before this
            // call. Hold the final episode-snapshot read and Series CAS write in
            // one serializable transaction, so no concurrent episode insert,
            // renumber, monitored change or file-link change can slip through
            // between the last read and the ownership update.
            if (expectedEpisodes == null)
            {
                throw new ArgumentNullException(nameof(expectedEpisodes));
            }

            using (var conn = _database.OpenConnection())
            using (var tran = conn.BeginTransaction(IsolationLevel.Serializable))
            {
                var actualEpisodes = conn.Query<Episode>(
                    """
                    SELECT "Id", "SeriesId", "SeasonNumber", "EpisodeNumber", "EpisodeFileId", "Monitored"
                      FROM "Episodes"
                     WHERE "SeriesId" = @seriesId
                     ORDER BY "Id"
                    """,
                    new { seriesId = original.Id },
                    tran).ToList();
                var snapshot = expectedEpisodes.OrderBy(e => e.Id).ToList();

                if (actualEpisodes.Count != snapshot.Count ||
                    actualEpisodes.Where((episode, index) =>
                    {
                        var expected = snapshot[index];
                        return episode.Id != expected.Id ||
                               episode.SeriesId != expected.SeriesId ||
                               episode.SeasonNumber != expected.SeasonNumber ||
                               episode.EpisodeNumber != expected.EpisodeNumber ||
                               episode.EpisodeFileId != expected.EpisodeFileId ||
                               episode.Monitored != expected.Monitored;
                    }).Any())
                {
                    return false;
                }

                var args = new
                {
                    targetSource = (int)target,
                    targetTvdbId,
                    seriesId = original.Id,
                    expectedSource = (int)original.MetadataSource,
                    expectedTvdbId = original.TvdbId,
                    expectedImdbId = original.ImdbId ?? string.Empty,
                    expectedTitle = original.Title,
                    expectedYear = original.Year,
                    expectedPath = original.Path,
                    expectedMonitored = original.Monitored,
                    expectedQualityProfileId = original.QualityProfileId
                };
                var changed = conn.Execute(sql, args, tran);

                if (changed != 1)
                {
                    return false;
                }

                tran.Commit();
            }

            original.MetadataSource = target;
            original.TvdbId = targetTvdbId;
            ModelUpdated(original);
            return true;
        }

        public Dictionary<int, int> AllSeriesTvdbIds()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"TvdbId\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, int>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, string> AllSeriesPaths()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"Path\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, string>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, List<int>> AllSeriesTags()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"Tags\" AS Value FROM \"Series\" WHERE \"Tags\" IS NOT NULL";
                return conn.Query<KeyValuePair<int, List<int>>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, int> AllSeriesQualityProfiles()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"QualityProfileId\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, int>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        private Series ReturnSingleSeriesOrThrow(List<Series> series)
        {
            if (series.Count == 0)
            {
                return null;
            }

            if (series.Count == 1)
            {
                return series.First();
            }

            throw new MultipleSeriesFoundException(series, "Expected one series, but found {0}. Matching series: {1}", series.Count, string.Join(", ", series));
        }
    }
}
