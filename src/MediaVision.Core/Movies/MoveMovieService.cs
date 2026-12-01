using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.Commands;
using MediaVision.Core.Movies.RootFolders;
using NLog;

namespace MediaVision.Core.Movies
{
    public class MoveMovieService : IExecute<MoveMovieCommand>
    {
        private readonly IMovieService _movieService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly Logger _logger;

        public MoveMovieService(
            IMovieService movieService,
            IMovieFileService movieFileService,
            IMovieRootFolderService rootFolderService,
            IMoviePathBuilder moviePathBuilder,
            IDiskProvider diskProvider,
            IDiskTransferService diskTransferService,
            Logger logger)
        {
            _movieService = movieService;
            _movieFileService = movieFileService;
            _rootFolderService = rootFolderService;
            _moviePathBuilder = moviePathBuilder;
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _logger = logger;
        }

        public void Execute(MoveMovieCommand message)
        {
            lock (MovieFolderPathGate.Sync)
            {
                Move(message);
            }
        }

        private void Move(MoveMovieCommand message)
        {
            var movie = _movieService.GetMovie(message.MovieId);
            var rootFolder = _rootFolderService.Get(message.DestinationRootFolderId);

            if (rootFolder == null)
            {
                throw new DirectoryNotFoundException(
                    $"Movie root folder {message.DestinationRootFolderId} does not exist.");
            }

            if (!_diskProvider.FolderExists(rootFolder.Path))
            {
                throw new DirectoryNotFoundException(
                    $"Movie root folder does not exist: {rootFolder.Path}");
            }

            if (!_diskProvider.FolderWritable(rootFolder.Path))
            {
                throw new UnauthorizedAccessException(
                    $"Movie root folder is not writable: {rootFolder.Path}");
            }

            var sourcePath = movie.Path;
            var destinationPath = BuildDestinationPath(movie, rootFolder);
            var files = _movieFileService.GetFilesByMovie(movie.Id);

            ValidateDestination(movie, rootFolder, destinationPath);

            if (sourcePath.IsNullOrWhiteSpace())
            {
                if (files.Any())
                {
                    throw new InvalidOperationException(
                        "Movie has tracked files but no current Movie path.");
                }

                if (_diskProvider.FolderExists(destinationPath))
                {
                    throw new IOException(
                        $"Movie destination folder already exists: {destinationPath}");
                }

                UpdatePersistedLocation(movie, rootFolder, destinationPath, files);
                return;
            }

            if (!sourcePath.IsPathValid(PathValidationType.CurrentOs))
            {
                throw new InvalidOperationException(
                    $"Movie source path is invalid: {sourcePath}");
            }

            if (sourcePath.PathEquals(destinationPath, StringComparison.Ordinal))
            {
                UpdatePersistedLocation(movie, rootFolder, destinationPath, files);
                return;
            }

            if (_diskProvider.FolderExists(destinationPath))
            {
                throw new IOException(
                    $"Movie destination folder already exists: {destinationPath}");
            }

            if (!_diskProvider.FolderExists(sourcePath))
            {
                if (files.Any())
                {
                    throw new DirectoryNotFoundException(
                        $"Movie source folder does not exist: {sourcePath}");
                }

                UpdatePersistedLocation(movie, rootFolder, destinationPath, files);
                return;
            }

            var sourceFilePaths = ValidateTrackedFiles(sourcePath, files);
            var destinationParent = Path.GetDirectoryName(destinationPath);

            if (destinationParent.IsNotNullOrWhiteSpace() &&
                !_diskProvider.FolderExists(destinationParent))
            {
                _diskProvider.CreateFolder(destinationParent);
            }

            _logger.ProgressInfo(
                "Moving Movie {0} from '{1}' to '{2}'",
                movie.Title,
                sourcePath,
                destinationPath);

            try
            {
                _diskTransferService.TransferFolder(
                    sourcePath,
                    destinationPath,
                    TransferMode.Move);

                ValidateMovedFiles(
                    destinationPath,
                    files,
                    sourceFilePaths);

                UpdatePersistedLocation(
                    movie,
                    rootFolder,
                    destinationPath,
                    files);
            }
            catch
            {
                TryRollbackPhysicalMove(
                    sourcePath,
                    destinationPath);
                throw;
            }

            _logger.ProgressInfo(
                "Movie {0} moved successfully to '{1}'",
                movie.Title,
                destinationPath);
        }

        private string BuildDestinationPath(
            Movie movie,
            MovieRootFolder rootFolder)
        {
            var originalRootFolderId = movie.RootFolderId;
            var originalRootFolderPath = movie.RootFolderPath;

            try
            {
                movie.RootFolderId = rootFolder.Id;
                movie.RootFolderPath = rootFolder.Path;
                return _moviePathBuilder.BuildPath(movie);
            }
            finally
            {
                movie.RootFolderId = originalRootFolderId;
                movie.RootFolderPath = originalRootFolderPath;
            }
        }

        private void ValidateDestination(
            Movie movie,
            MovieRootFolder rootFolder,
            string destinationPath)
        {
            if (destinationPath.IsNullOrWhiteSpace() ||
                !destinationPath.IsPathValid(PathValidationType.CurrentOs))
            {
                throw new InvalidOperationException(
                    $"Movie destination path is invalid: {destinationPath}");
            }

            if (!rootFolder.Path.IsParentPath(destinationPath))
            {
                throw new InvalidOperationException(
                    $"Movie destination path '{destinationPath}' is outside root folder '{rootFolder.Path}'.");
            }

            var existingMovie = _movieService.FindByPath(destinationPath);
            if (existingMovie != null && existingMovie.Id != movie.Id)
            {
                throw new InvalidOperationException(
                    $"Another Movie already uses destination path '{destinationPath}'.");
            }
        }

        private Dictionary<int, string> ValidateTrackedFiles(
            string sourcePath,
            List<MovieFile> files)
        {
            var paths = new Dictionary<int, string>();

            foreach (var movieFile in files)
            {
                var currentPath = movieFile.Path.IsNotNullOrWhiteSpace()
                    ? movieFile.Path
                    : Path.Combine(sourcePath, movieFile.RelativePath);

                if (!sourcePath.IsParentPath(currentPath))
                {
                    throw new InvalidOperationException(
                        $"Tracked Movie file is outside the Movie folder: {currentPath}");
                }

                if (!_diskProvider.FileExists(currentPath))
                {
                    throw new FileNotFoundException(
                        "Tracked Movie file does not exist.",
                        currentPath);
                }

                paths[movieFile.Id] = currentPath;
            }

            return paths;
        }

        private void ValidateMovedFiles(
            string destinationPath,
            List<MovieFile> files,
            Dictionary<int, string> sourceFilePaths)
        {
            foreach (var movieFile in files)
            {
                var relativePath = movieFile.RelativePath.IsNotNullOrWhiteSpace()
                    ? movieFile.RelativePath
                    : Path.GetFileName(sourceFilePaths[movieFile.Id]);
                var movedPath = Path.Combine(destinationPath, relativePath);

                if (!_diskProvider.FileExists(movedPath))
                {
                    throw new FileNotFoundException(
                        "Movie file was not found after moving the Movie folder.",
                        movedPath);
                }
            }
        }

        private void UpdatePersistedLocation(
            Movie movie,
            MovieRootFolder rootFolder,
            string destinationPath,
            List<MovieFile> files)
        {
            var originalMoviePath = movie.Path;
            var originalRootFolderId = movie.RootFolderId;
            var originalRootFolderPath = movie.RootFolderPath;
            var originalFilePaths = files.ToDictionary(
                file => file.Id,
                file => file.Path);

            try
            {
                foreach (var movieFile in files)
                {
                    movieFile.Path = Path.Combine(
                        destinationPath,
                        movieFile.RelativePath);
                }

                if (files.Any())
                {
                    _movieFileService.UpdateMany(files);
                }

                movie.Path = destinationPath;
                movie.RootFolderId = rootFolder.Id;
                movie.RootFolderPath = rootFolder.Path;
                _movieService.UpdateMovie(movie);
            }
            catch
            {
                movie.Path = originalMoviePath;
                movie.RootFolderId = originalRootFolderId;
                movie.RootFolderPath = originalRootFolderPath;

                foreach (var movieFile in files)
                {
                    movieFile.Path = originalFilePaths[movieFile.Id];
                }

                try
                {
                    if (files.Any())
                    {
                        _movieFileService.UpdateMany(files);
                    }

                    _movieService.UpdateMovie(movie);
                }
                catch (Exception rollbackException)
                {
                    _logger.Error(
                        rollbackException,
                        "Failed to restore Movie database paths after move failure for {0}",
                        movie.Title);
                }

                throw;
            }
        }

        private void TryRollbackPhysicalMove(
            string sourcePath,
            string destinationPath)
        {
            try
            {
                if (_diskProvider.FolderExists(destinationPath) &&
                    !_diskProvider.FolderExists(sourcePath))
                {
                    var sourceParent = Path.GetDirectoryName(sourcePath);
                    if (sourceParent.IsNotNullOrWhiteSpace() &&
                        !_diskProvider.FolderExists(sourceParent))
                    {
                        _diskProvider.CreateFolder(sourceParent);
                    }

                    _diskTransferService.TransferFolder(
                        destinationPath,
                        sourcePath,
                        TransferMode.Move);
                }
            }
            catch (Exception rollbackException)
            {
                _logger.Error(
                    rollbackException,
                    "Failed to roll back Movie folder move from '{0}' to '{1}'",
                    destinationPath,
                    sourcePath);
            }
        }
    }
}
