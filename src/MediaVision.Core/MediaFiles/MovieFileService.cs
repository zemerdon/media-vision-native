using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.MediaFiles
{
    public interface IMovieFileService
    {
        MovieFile Add(MovieFile movieFile);
        MovieFile Get(int id);
        MovieFile Update(MovieFile movieFile);
        void UpdateMany(List<MovieFile> movieFiles);
        void Delete(int id, DeleteMediaFileReason reason);
        List<MovieFile> GetAllFiles();
        List<MovieFile> GetFilesByMovie(int movieId);
        List<MovieFile> GetFilesWithRelativePath(int movieId, string relativePath);
    }

    public class MovieFileService : IMovieFileService
    {
        private readonly IMovieFileRepository _movieFileRepository;
        private readonly IEventAggregator _eventAggregator;

        public MovieFileService(
            IMovieFileRepository movieFileRepository,
            IEventAggregator eventAggregator)
        {
            _movieFileRepository = movieFileRepository;
            _eventAggregator = eventAggregator;
        }

        public MovieFile Add(MovieFile movieFile)
        {
            return _movieFileRepository.Insert(movieFile);
        }

        public MovieFile Get(int id)
        {
            return _movieFileRepository.Get(id);
        }

        public MovieFile Update(MovieFile movieFile)
        {
            return _movieFileRepository.Update(movieFile);
        }

        public void UpdateMany(List<MovieFile> movieFiles)
        {
            _movieFileRepository.UpdateMany(movieFiles);
        }

        public void Delete(int id, DeleteMediaFileReason reason)
        {
            var movieFile = _movieFileRepository.Get(id);
            _movieFileRepository.Delete(id);
            _eventAggregator.PublishEvent(new MovieFileDeletedEvent(movieFile, reason));
        }

        public List<MovieFile> GetAllFiles()
        {
            return _movieFileRepository.All().ToList();
        }

        public List<MovieFile> GetFilesByMovie(int movieId)
        {
            return _movieFileRepository.GetFilesByMovie(movieId);
        }

        public List<MovieFile> GetFilesWithRelativePath(int movieId, string relativePath)
        {
            return _movieFileRepository.GetFilesWithRelativePath(movieId, relativePath);
        }
    }
}
