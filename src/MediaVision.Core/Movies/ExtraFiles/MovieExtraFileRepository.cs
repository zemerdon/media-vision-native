using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.ExtraFiles
{
    public interface IMovieExtraFileRepository : IBasicRepository<MovieExtraFile>
    {
        List<MovieExtraFile> GetFilesByMovie(int movieId);
        List<MovieExtraFile> GetFilesByMovieFile(int movieFileId);
        MovieExtraFile FindByPath(int movieId, string relativePath);
        void DeleteForMovies(List<int> movieIds);
        void DeleteForMovieFile(int movieFileId);
    }

    public class MovieExtraFileRepository :
        BasicRepository<MovieExtraFile>,
        IMovieExtraFileRepository
    {
        public MovieExtraFileRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<MovieExtraFile> GetFilesByMovie(int movieId)
        {
            return Query(file => file.MovieId == movieId).ToList();
        }

        public List<MovieExtraFile> GetFilesByMovieFile(int movieFileId)
        {
            return Query(file => file.MovieFileId == movieFileId).ToList();
        }

        public MovieExtraFile FindByPath(int movieId, string relativePath)
        {
            return Query(file =>
                    file.MovieId == movieId &&
                    file.RelativePath == relativePath)
                .SingleOrDefault();
        }

        public void DeleteForMovies(List<int> movieIds)
        {
            Delete(file => movieIds.Contains(file.MovieId));
        }

        public void DeleteForMovieFile(int movieFileId)
        {
            Delete(file => file.MovieFileId == movieFileId);
        }
    }
}
