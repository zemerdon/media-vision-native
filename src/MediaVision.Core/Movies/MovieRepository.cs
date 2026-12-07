using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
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

        // Path-only change; file and extra-file rows are relative to Movie.Path.
        // The native move runs before commit, under the ownership transaction.
        void RenameAuditedFolder(Movie owner, int rootId, string rootPath, string source, string destination, Action move, Action restore);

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

        public void RenameAuditedFolder(Movie owner, int rootId, string rootPath, string source, string destination, Action move, Action restore)
        {
            static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            static bool Same(string a, string b) => string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);
            static bool Contains(string a, string b) => Same(a, b) ||
                Full(b).StartsWith(Path.EndsInDirectorySeparator(Full(a)) ? Full(a) : Full(a) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase);
            static bool Overlap(string a, string b) => Contains(a, b) || Contains(b, a);

            using var conn = _database.OpenConnection();
            using var transaction = conn.BeginTransaction(IsolationLevel.Serializable);
            var moved = false;
            try
            {
                var roots = conn.Query<(int Id, string Path)>("SELECT \"Id\", \"Path\" FROM \"MovieRootFolders\"", transaction: transaction).ToList();
                if (!roots.Any(row => row.Id == rootId && Same(row.Path, rootPath)) ||
                    roots.Any(row => row.Id != rootId && (Overlap(row.Path, source) || Overlap(row.Path, destination))))
                {
                    throw new InvalidOperationException("The Movie root changed or overlaps the correction. Scan again.");
                }

                var movies = conn.Query<(int Id, string Path, int RootFolderId)>(
                    "SELECT \"Id\", \"Path\", \"RootFolderId\" FROM \"Movies\"", transaction: transaction).ToList();
                var overlaps = movies.Where(row => !string.IsNullOrWhiteSpace(row.Path) &&
                    (Overlap(row.Path, source) || Overlap(row.Path, destination))).ToList();
                if ((owner == null && overlaps.Count != 0) ||
                    (owner != null && (overlaps.Count != 1 || overlaps[0].Id != owner.Id ||
                        overlaps[0].Path != owner.Path || overlaps[0].RootFolderId != owner.RootFolderId ||
                        (owner.RootFolderId != 0 && owner.RootFolderId != rootId) || !Same(owner.Path, source))))
                {
                    throw new InvalidOperationException("The Movie folder ownership changed or is ambiguous. Scan again.");
                }

                if (owner != null)
                {
                    // Never change or discard file links. Validate their exact
                    // relative targets before moving the containing directory.
                    const string trackedSql = """
                        SELECT "RelativePath" FROM "MovieFiles" WHERE "MovieId" = @id
                        UNION ALL
                        SELECT "RelativePath" FROM "MovieExtraFiles" WHERE "MovieId" = @id
                        UNION ALL
                        SELECT "RelativePath" FROM "MovieMetadataFiles" WHERE "MovieId" = @id
                        """;
                    var tracked = conn.Query<string>(trackedSql, new { id = owner.Id }, transaction);
                    foreach (var relative in tracked)
                    {
                        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) ||
                            relative != Path.GetFileName(relative) || !File.Exists(Path.Combine(source, relative)))
                        {
                            throw new InvalidOperationException("A tracked Movie file is missing or outside the direct folder. Inspect manually.");
                        }
                    }

                    const string updateSql = """
                        UPDATE "Movies" SET "Path" = @destination
                        WHERE "Id" = @id AND "Path" = @oldPath AND "RootFolderId" = @oldRootId
                        """;
                    var changed = conn.Execute(updateSql, new { destination, id = owner.Id, oldPath = owner.Path, oldRootId = owner.RootFolderId }, transaction);
                    if (changed != 1)
                    {
                        throw new InvalidOperationException("The Movie path changed. Scan again.");
                    }
                }

                move();
                moved = true;
                transaction.Commit();
            }
            catch
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // A failed commit can have an uncertain outcome. Never
                    // blindly move the folder back if the database committed.
                    throw new InvalidOperationException("Movie path transaction outcome is uncertain. Check the folder and Movie path before retrying.");
                }

                if (moved)
                {
                    try
                    {
                        restore();
                    }
                    catch
                    {
                        throw new InvalidOperationException("Movie path update failed and the folder could not be restored. Check the original and suggested paths before retrying.");
                    }
                }

                throw;
            }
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
