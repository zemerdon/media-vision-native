using System;
using System.IO;
using System.Net;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Exceptions;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.RootFolders;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public interface IDeleteMovieFiles
    {
        void DeleteMovieFile(Movie movie, MovieFile movieFile);
        void DeleteMovieFile(Movie movie, MovieFile movieFile, DeleteMediaFileReason reason);
    }

    public class MovieFileDeletionService :
        IDeleteMovieFiles,
        IHandle<MovieFileDeletedEvent>
    {
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieRecycleBinProvider _recycleBinProvider;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMovieMediaManagementConfigService _mediaManagementConfigService;
        private readonly IMovieService _movieService;
        private readonly Logger _logger;

        public MovieFileDeletionService(
            IDiskProvider diskProvider,
            IMovieRecycleBinProvider recycleBinProvider,
            IMovieFileService movieFileService,
            IMovieRootFolderService rootFolderService,
            IMovieMediaManagementConfigService mediaManagementConfigService,
            IMovieService movieService,
            Logger logger)
        {
            _diskProvider = diskProvider;
            _recycleBinProvider = recycleBinProvider;
            _movieFileService = movieFileService;
            _rootFolderService = rootFolderService;
            _mediaManagementConfigService = mediaManagementConfigService;
            _movieService = movieService;
            _logger = logger;
        }

        public void DeleteMovieFile(Movie movie, MovieFile movieFile)
        {
            DeleteMovieFile(movie, movieFile, DeleteMediaFileReason.Manual);
        }

        public void DeleteMovieFile(
            Movie movie,
            MovieFile movieFile,
            DeleteMediaFileReason reason)
        {
            if (movie == null)
            {
                throw new ArgumentNullException(nameof(movie));
            }

            if (movieFile == null)
            {
                throw new ArgumentNullException(nameof(movieFile));
            }

            if (movieFile.MovieId != movie.Id)
            {
                throw Conflict("Movie file does not belong to the requested Movie.");
            }

            if (movie.Path.IsNullOrWhiteSpace())
            {
                throw Conflict("Movie has no library path; refusing media deletion.");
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

            var fullPath = Path.GetFullPath(Path.Combine(movie.Path, movieFile.RelativePath));

            if (!movie.Path.IsParentPath(fullPath))
            {
                throw Conflict(
                    $"Movie file path '{fullPath}' is outside Movie path '{movie.Path}'; refusing media deletion.");
            }

            if (_diskProvider.FolderExists(movie.Path) && _diskProvider.FileExists(fullPath))
            {
                _logger.Info(
                    "Deleting Movie file with reason {0}: {1}",
                    reason,
                    fullPath);

                var subfolder = _diskProvider
                    .GetParentFolder(movie.Path)
                    .GetRelativePath(_diskProvider.GetParentFolder(fullPath));

                try
                {
                    _recycleBinProvider.DeleteFile(fullPath, subfolder);
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Unable to delete Movie file: {0}", fullPath);
                    throw new MediaVisionClientException(
                        HttpStatusCode.InternalServerError,
                        "Unable to delete Movie file");
                }
            }

            _movieFileService.Delete(movieFile.Id, reason);
        }

        [EventHandleOrder(EventHandleOrder.Last)]
        public void Handle(MovieFileDeletedEvent message)
        {
            var config =
                _mediaManagementConfigService.GetConfig() ??
                MovieMediaManagementConfig.Default;

            if (!config.DeleteEmptyFolders)
            {
                return;
            }

            var movie = _movieService.GetMovie(message.MovieFile.MovieId);
            var moviePath = movie.Path;

            if (moviePath.IsNullOrWhiteSpace() ||
                message.MovieFile.RelativePath.IsNullOrWhiteSpace())
            {
                return;
            }

            var folder = Path.Combine(
                    moviePath,
                    message.MovieFile.RelativePath)
                .GetParentPath();

            while (moviePath.IsParentPath(folder))
            {
                if (_diskProvider.FolderExists(folder))
                {
                    _diskProvider.RemoveEmptySubfolders(folder);
                }

                folder = folder.GetParentPath();
            }

            _diskProvider.RemoveEmptySubfolders(moviePath);

            if (_diskProvider.FolderEmpty(moviePath))
            {
                _diskProvider.DeleteFolder(moviePath, true);
            }
        }

        private static MediaVisionClientException Conflict(string message)
        {
            return new MediaVisionClientException(HttpStatusCode.Conflict, message);
        }
    }
}
