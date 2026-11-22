using System;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles.EpisodeImport;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.RootFolders;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public interface IMoveMovieFiles
    {
        MovieFile MoveMovieFile(MovieFile movieFile, Movie movie);
    }

    public class MovieFileMovingService : IMoveMovieFiles
    {
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDiskProvider _diskProvider;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IMovieMediaFileAttributeService _mediaFileAttributeService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly Logger _logger;

        public MovieFileMovingService(
            IDiskTransferService diskTransferService,
            IDiskProvider diskProvider,
            IMoviePathBuilder moviePathBuilder,
            IMovieMediaFileAttributeService mediaFileAttributeService,
            IMovieRootFolderService rootFolderService,
            Logger logger)
        {
            _diskTransferService = diskTransferService;
            _diskProvider = diskProvider;
            _moviePathBuilder = moviePathBuilder;
            _mediaFileAttributeService = mediaFileAttributeService;
            _rootFolderService = rootFolderService;
            _logger = logger;
        }

        public MovieFile MoveMovieFile(MovieFile movieFile, Movie movie)
        {
            var sourcePath = movieFile.Path.IsNotNullOrWhiteSpace()
                ? movieFile.Path
                : Path.Combine(movie.Path, movieFile.RelativePath);
            var destinationPath = _moviePathBuilder.BuildFilePath(
                movie,
                movieFile);

            if (!_diskProvider.FileExists(sourcePath))
            {
                throw new FileNotFoundException("Movie file path does not exist", sourcePath);
            }

            if (sourcePath.PathEquals(destinationPath, StringComparison.Ordinal))
            {
                throw new SameFilenameException(
                    "Movie file source and destination are the same",
                    sourcePath);
            }

            var rootFolder = _rootFolderService.GetBestRootFolderPath(movie.Path);

            if (rootFolder.IsNullOrWhiteSpace())
            {
                throw new RootFolderNotFoundException(
                    $"Root folder was not found, '{movie.Path}' is not a subdirectory of a defined Movie root folder.");
            }

            if (!_diskProvider.FolderExists(rootFolder))
            {
                throw new RootFolderNotFoundException(
                    $"Root folder '{rootFolder}' was not found.");
            }

            var destinationFolder = Path.GetDirectoryName(destinationPath);
            if (!_diskProvider.FolderExists(destinationFolder))
            {
                _diskProvider.CreateFolder(destinationFolder);
            }

            _mediaFileAttributeService.SetFolderPermissions(destinationFolder);

            _logger.Debug("Renaming Movie file [{0}] to [{1}]", sourcePath, destinationPath);
            _diskTransferService.TransferFile(
                sourcePath,
                destinationPath,
                TransferMode.Move);

            try
            {
                _mediaFileAttributeService.SetFolderLastWriteTime(
                    movie.Path,
                    movieFile.DateAdded);
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Unable to set Movie folder last write time");
            }

            _mediaFileAttributeService.SetFilePermissions(destinationPath);

            movieFile.Path = destinationPath;
            movieFile.RelativePath = movie.Path.GetRelativePath(destinationPath);
            return movieFile;
        }
    }
}
