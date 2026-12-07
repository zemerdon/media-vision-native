using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Metadata.Files
{
    public interface IMovieMetadataFileRepository :
        IBasicRepository<MovieMetadataFile>
    {
        List<MovieMetadataFile> GetFilesByMovie(int movieId);
        List<MovieMetadataFile> GetFilesByMovieFile(int movieFileId);
        MovieMetadataFile FindByMovieFileAndConsumer(
            int movieFileId,
            string consumer,
            MovieMetadataType type);
        void DeleteForMovies(List<int> movieIds);
        void DeleteForMovieFile(int movieFileId);
    }

    public class MovieMetadataFileRepository :
        BasicRepository<MovieMetadataFile>,
        IMovieMetadataFileRepository
    {
        public MovieMetadataFileRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<MovieMetadataFile> GetFilesByMovie(int movieId)
        {
            return Query(file => file.MovieId == movieId).ToList();
        }

        public List<MovieMetadataFile> GetFilesByMovieFile(int movieFileId)
        {
            return Query(file => file.MovieFileId == movieFileId).ToList();
        }

        public MovieMetadataFile FindByMovieFileAndConsumer(
            int movieFileId,
            string consumer,
            MovieMetadataType type)
        {
            return Query(file =>
                    file.MovieFileId == movieFileId &&
                    file.Consumer == consumer &&
                    file.Type == type)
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
