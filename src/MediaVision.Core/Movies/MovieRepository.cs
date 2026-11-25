using System.Collections.Generic;
using System.Linq;
using Dapper;
using MediaVision.Common.Extensions;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.MetadataSource;

namespace MediaVision.Core.Movies
{
    public interface IMovieRepository : IBasicRepository<Movie>
    {
        Movie FindByImdbId(string imdbId);
        Movie FindByTmdbId(int tmdbId);
        Movie FindByPath(string path);
        List<Movie> FindByTitle(string cleanTitle);

        // Strictly link an independently verified secondary IMDb ID to an
        // existing TMDb-owned Movie. Atomic compare-and-set changes only
        // ImdbId; never switches metadata ownership or edits media settings.
        bool TryLinkImdbIdentity(Movie original, string newId);

        // Correct only the Movie identity and display metadata. Keep path,
        // file, profile, monitoring, Movie root and legacy TMDB ID untouched.
        bool TryFixImdbIdentity(
            Movie original,
            string newId,
            string newTitle,
            string newOriginalTitle,
            string newCleanTitle,
            int newYear);
    }

    public class MovieRepository : BasicRepository<Movie>, IMovieRepository
    {
        public MovieRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public bool TryLinkImdbIdentity(Movie original, string newId)
        {
            const string sql = """
                UPDATE "Movies"
                   SET "ImdbId" = @newId
                 WHERE "Id" = @id
                   AND COALESCE("ImdbId", '') = ''
                   AND "MetadataSource" = @tmdbSource
                   AND "TmdbId" = @oldTmdbId
                   AND "Title" = @oldTitle
                   AND COALESCE("Year", 0) = @oldYear
                   AND COALESCE("Path", '') = @oldPath
                   AND "Monitored" = @oldMonitored
                   AND COALESCE("QualityProfileId", 0) = @oldQualityProfileId
                   AND NOT EXISTS
                   (
                       SELECT 1
                         FROM "Movies" other
                        WHERE other."Id" <> @id
                          AND lower(other."ImdbId") = lower(@newId)
                   )
                """;
            using var conn = _database.OpenConnection();
            var changed = conn.Execute(sql, new
            {
                id = original.Id,
                newId,
                tmdbSource = (int)MovieMetadataSource.Tmdb,
                oldTmdbId = original.TmdbId,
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

        public bool TryFixImdbIdentity(
            Movie original,
            string newId,
            string newTitle,
            string newOriginalTitle,
            string newCleanTitle,
            int newYear)
        {
            const string sql = """
                UPDATE "Movies"
                   SET "ImdbId" = @newId,
                       "MetadataSource" = @imdbSource,
                       "Title" = @newTitle,
                       "OriginalTitle" = @newOriginalTitle,
                       "CleanTitle" = @newCleanTitle,
                       "SortTitle" = @newTitle,
                       "Year" = @newYear
                 WHERE "Id" = @id
                   AND COALESCE("ImdbId", '') = @oldImdbId
                   AND "MetadataSource" = @oldSource
                   AND "Title" = @oldTitle
                   AND COALESCE("Year", 0) = @oldYear
                   AND COALESCE("TmdbId", 0) = @oldTmdbId
                   AND COALESCE("Path", '') = @oldPath
                   AND "Monitored" = @oldMonitored
                   AND COALESCE("QualityProfileId", 0) = @oldQualityProfileId
                """;
            using var conn = _database.OpenConnection();
            var changed = conn.Execute(sql, new
            {
                id = original.Id,
                newId,
                imdbSource = (int)MovieMetadataSource.Imdb,
                newTitle,
                newOriginalTitle,
                newCleanTitle,
                newYear,
                oldImdbId = original.ImdbId ?? string.Empty,
                oldSource = (int)original.MetadataSource,
                oldTitle = original.Title,
                oldYear = original.Year,
                oldTmdbId = original.TmdbId,
                oldPath = original.Path ?? string.Empty,
                oldMonitored = original.Monitored,
                oldQualityProfileId = original.QualityProfileId
            });

            if (changed != 1)
            {
                return false;
            }

            original.ImdbId = newId;
            original.MetadataSource = MovieMetadataSource.Imdb;
            original.Title = newTitle;
            original.OriginalTitle = newOriginalTitle;
            original.CleanTitle = newCleanTitle;
            original.SortTitle = newTitle;
            original.Year = newYear;
            ModelUpdated(original);
            return true;
        }

        public Movie FindByImdbId(string imdbId)
        {
            if (imdbId.IsNullOrWhiteSpace())
            {
                return null;
            }

            return Query(movie => movie.ImdbId == imdbId).SingleOrDefault();
        }

        public Movie FindByTmdbId(int tmdbId)
        {
            return tmdbId <= 0 ? null : Query(movie => movie.TmdbId == tmdbId).SingleOrDefault();
        }

        public Movie FindByPath(string path)
        {
            return Query(movie => movie.Path == path).FirstOrDefault();
        }

        public List<Movie> FindByTitle(string cleanTitle)
        {
            return Query(movie => movie.CleanTitle == cleanTitle).ToList();
        }
    }
}
