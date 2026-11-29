using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Qualities;

namespace MediaVision.Core.MediaFiles
{
    public interface IMovieFileRepository : IBasicRepository<MovieFile>
    {
        List<MovieFile> GetFilesByMovie(int movieId);
        List<MovieFile> GetFilesWithRelativePath(int movieId, string relativePath);
        void DeleteForMovies(List<int> movieIds);
    }

    public class MovieFileRepository : BasicRepository<MovieFile>, IMovieFileRepository
    {
        public MovieFileRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        protected override List<MovieFile> Query(SqlBuilder builder)
        {
            var files = base.Query(builder);
            foreach (var file in files)
            {
                MovieQualityCatalog.Normalize(file.Quality);
            }

            return files;
        }

        public List<MovieFile> GetFilesByMovie(int movieId)
        {
            return Query(file => file.MovieId == movieId).ToList();
        }

        public List<MovieFile> GetFilesWithRelativePath(int movieId, string relativePath)
        {
            return Query(file => file.MovieId == movieId && file.RelativePath == relativePath).ToList();
        }

        public void DeleteForMovies(List<int> movieIds)
        {
            Delete(file => movieIds.Contains(file.MovieId));
        }
    }
}
