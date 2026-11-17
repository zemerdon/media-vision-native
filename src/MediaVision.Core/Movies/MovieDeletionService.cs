using System.Collections.Generic;
using System.Linq;
using System.Net;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download.History;
using MediaVision.Core.Exceptions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Blocklisting;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Core.Movies.RootFolders;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IMovieDeletionService
    {
        void DeleteMovie(int movieId, bool deleteFiles);
    }

    public class MovieDeletionService : IMovieDeletionService
    {
        private readonly IMovieRepository _movieRepository;
        private readonly IMovieFileRepository _movieFileRepository;
        private readonly IDownloadHistoryRepository _downloadHistoryRepository;
        private readonly IMovieBlocklistRepository _movieBlocklistRepository;
        private readonly IMovieMetadataFileRepository _movieMetadataFileRepository;
        private readonly IMoviePendingReleaseRepository _moviePendingReleaseRepository;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieRecycleBinProvider _recycleBinProvider;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public MovieDeletionService(
            IMovieRepository movieRepository,
            IMovieFileRepository movieFileRepository,
            IDownloadHistoryRepository downloadHistoryRepository,
            IMovieBlocklistRepository movieBlocklistRepository,
            IMovieMetadataFileRepository movieMetadataFileRepository,
            IMoviePendingReleaseRepository moviePendingReleaseRepository,
            IMovieRootFolderService rootFolderService,
            IDiskProvider diskProvider,
            IMovieRecycleBinProvider recycleBinProvider,
            IEventAggregator eventAggregator,
            Logger logger)
        {
            _movieRepository = movieRepository;
            _movieFileRepository = movieFileRepository;
            _downloadHistoryRepository = downloadHistoryRepository;
            _movieBlocklistRepository = movieBlocklistRepository;
            _movieMetadataFileRepository = movieMetadataFileRepository;
            _moviePendingReleaseRepository = moviePendingReleaseRepository;
            _rootFolderService = rootFolderService;
            _diskProvider = diskProvider;
            _recycleBinProvider = recycleBinProvider;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public void DeleteMovie(int movieId, bool deleteFiles)
        {
            var movie = _movieRepository.Get(movieId);

            if (deleteFiles)
            {
                DeleteMovieFolder(movie);
            }

            var movieIds = new List<int> { movie.Id };

            _downloadHistoryRepository.DeleteByMovieIds(movieIds);
            _movieBlocklistRepository.DeleteForMovies(movieIds);
            _movieMetadataFileRepository.DeleteForMovies(movieIds);
            _moviePendingReleaseRepository.DeleteForMovies(movieIds);
            _movieFileRepository.DeleteForMovies(movieIds);
            _movieRepository.Delete(movie.Id);
            _eventAggregator.PublishEvent(new MovieDeletedEvent(movie, deleteFiles));

            _logger.Info(
                "Deleted Movie {0}. Media files deleted: {1}",
                movie,
                deleteFiles);
        }

        private void DeleteMovieFolder(Movie movie)
        {
            if (movie.Path.IsNullOrWhiteSpace())
            {
                throw Conflict(
                    "Movie has no library path; refusing media deletion.");
            }

            var rootPath = _rootFolderService.GetBestRootFolderPath(movie.Path);

            if (rootPath.IsNullOrWhiteSpace() || !_diskProvider.FolderExists(rootPath))
            {
                throw Conflict(
                    $"Movie root folder for '{movie.Title}' is unavailable; refusing media deletion.");
            }

            if (movie.Path.PathEquals(rootPath))
            {
                throw Conflict(
                    $"Movie path '{movie.Path}' is the Movie root folder; refusing media deletion.");
            }

            if (_diskProvider.GetDirectories(rootPath).Empty())
            {
                throw Conflict(
                    $"Movie root folder '{rootPath}' is empty; refusing media deletion as an offline-storage failsafe.");
            }

            var otherMovies = _movieRepository.All()
                .Where(other => other.Id != movie.Id && other.Path.IsNotNullOrWhiteSpace())
                .ToList();

            foreach (var other in otherMovies)
            {
                if (movie.Path.PathEquals(other.Path) ||
                    movie.Path.IsParentPath(other.Path))
                {
                    throw Conflict(
                        $"Movie path '{movie.Path}' is shared with or contains another Movie path; refusing media deletion.");
                }
            }

            if (_diskProvider.FolderExists(movie.Path))
            {
                _logger.Info("Deleting Movie folder by explicit request: {0}", movie.Path);
                _recycleBinProvider.DeleteFolder(movie.Path);
            }
        }

        private static MediaVisionClientException Conflict(string message)
        {
            return new MediaVisionClientException(HttpStatusCode.Conflict, message);
        }
    }
}
