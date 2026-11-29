using System;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.Metadata.Files;
using NLog;

namespace MediaVision.Core.Movies.Metadata
{
    public class MovieMetadataService :
        IHandle<MovieScannedEvent>,
        IHandle<MovieDownloadCompletedEvent>,
        IHandle<MovieRenamedEvent>,
        IHandle<MovieFileDeletedEvent>,
        IHandle<MovieDeletedEvent>
    {
        private readonly IMovieMetadataFactory _metadataFactory;
        private readonly IMovieMetadataFileService _metadataFileService;
        private readonly IMovieService _movieService;
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieRecycleBinProvider _recycleBinProvider;
        private readonly IMovieMediaFileAttributeService _mediaFileAttributeService;
        private readonly Logger _logger;

        public MovieMetadataService(
            IMovieMetadataFactory metadataFactory,
            IMovieMetadataFileService metadataFileService,
            IMovieService movieService,
            IDiskProvider diskProvider,
            IMovieRecycleBinProvider recycleBinProvider,
            IMovieMediaFileAttributeService mediaFileAttributeService,
            Logger logger)
        {
            _metadataFactory = metadataFactory;
            _metadataFileService = metadataFileService;
            _movieService = movieService;
            _diskProvider = diskProvider;
            _recycleBinProvider = recycleBinProvider;
            _mediaFileAttributeService = mediaFileAttributeService;
            _logger = logger;
        }

        public void Handle(MovieScannedEvent message)
        {
            CleanMissingMetadata(message.Movie);

            foreach (var movieFile in message.MovieFiles)
            {
                CreateMetadata(message.Movie, movieFile);
            }
        }

        public void Handle(MovieDownloadCompletedEvent message)
        {
            var movie = _movieService.GetMovie(message.MovieId);
            CreateMetadata(movie, message.MovieFile);
        }

        public void Handle(MovieRenamedEvent message)
        {
            var availableProviders = _metadataFactory
                .GetAvailableProviders()
                .ToDictionary(
                    provider => provider.GetType().Name,
                    provider => provider);

            foreach (var renamedFile in message.RenamedFiles)
            {
                var metadataFiles = _metadataFileService
                    .GetFilesByMovieFile(renamedFile.MovieFile.Id);

                foreach (var metadataFile in metadataFiles)
                {
                    if (!availableProviders.TryGetValue(
                            metadataFile.Consumer,
                            out var provider))
                    {
                        continue;
                    }

                    var existingPath = Path.Combine(
                        message.Movie.Path,
                        metadataFile.RelativePath);
                    var newPath = provider.GetFilenameAfterMove(
                        message.Movie,
                        renamedFile.MovieFile,
                        metadataFile);

                    if (newPath.PathEquals(
                            existingPath,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (_diskProvider.FileExists(existingPath))
                    {
                        var parent = Path.GetDirectoryName(newPath);
                        if (parent.IsNotNullOrWhiteSpace())
                        {
                            _diskProvider.EnsureFolder(parent);
                        }

                        _diskProvider.MoveFile(existingPath, newPath);
                    }

                    metadataFile.RelativePath =
                        message.Movie.Path.GetRelativePath(newPath);
                    metadataFile.Extension = Path.GetExtension(newPath);
                    _metadataFileService.Upsert(metadataFile);
                }

                CreateMetadata(message.Movie, renamedFile.MovieFile);
            }
        }

        public void Handle(MovieFileDeletedEvent message)
        {
            var metadataFiles = _metadataFileService
                .GetFilesByMovieFile(message.MovieFile.Id);

            if (metadataFiles.Empty())
            {
                return;
            }

            var movie = _movieService.GetMovie(message.MovieFile.MovieId);

            if (message.Reason != DeleteMediaFileReason.NoLinkedEpisodes)
            {
                foreach (var metadataFile in metadataFiles)
                {
                    var path = Path.Combine(
                        movie.Path,
                        metadataFile.RelativePath);

                    if (_diskProvider.FileExists(path))
                    {
                        var subfolder = _diskProvider
                            .GetParentFolder(movie.Path)
                            .GetRelativePath(
                                _diskProvider.GetParentFolder(path));

                        _recycleBinProvider.DeleteFile(path, subfolder);
                    }
                }
            }

            _metadataFileService.DeleteForMovieFile(message.MovieFile.Id);
        }

        public void Handle(MovieDeletedEvent message)
        {
            // MovieDeletionService removes rows directly before deleting the
            // Movie. This event handler is intentionally a no-op so Movie
            // metadata cleanup does not depend on event ordering.
        }

        private void CreateMetadata(Movie movie, MovieFile movieFile)
        {
            if (movie.Path.IsNullOrWhiteSpace() ||
                !_diskProvider.FolderExists(movie.Path))
            {
                return;
            }

            foreach (var consumer in _metadataFactory.Enabled())
            {
                ProcessMovieMetadata(consumer, movie, movieFile);
            }
        }

        private void ProcessMovieMetadata(
            IMovieMetadata consumer,
            Movie movie,
            MovieFile movieFile)
        {
            var result = consumer.MovieMetadata(movie, movieFile);
            if (result == null)
            {
                return;
            }

            var fullPath = Path.Combine(movie.Path, result.RelativePath);
            var metadata = _metadataFileService
                .FindByMovieFileAndConsumer(
                    movieFile.Id,
                    consumer.GetType().Name,
                    MovieMetadataType.MovieMetadata) ??
                new MovieMetadataFile
                {
                    MovieId = movie.Id,
                    MovieFileId = movieFile.Id,
                    Consumer = consumer.GetType().Name,
                    Type = MovieMetadataType.MovieMetadata
                };

            var hash = result.Contents.SHA256Hash();

            if (metadata.Hash == hash &&
                metadata.RelativePath == result.RelativePath &&
                _diskProvider.FileExists(fullPath))
            {
                return;
            }

            if (metadata.RelativePath.IsNotNullOrWhiteSpace() &&
                metadata.RelativePath != result.RelativePath)
            {
                var oldPath = Path.Combine(
                    movie.Path,
                    metadata.RelativePath);

                if (_diskProvider.FileExists(oldPath))
                {
                    _recycleBinProvider.DeleteFile(
                        oldPath,
                        _diskProvider
                            .GetParentFolder(movie.Path)
                            .GetRelativePath(
                                _diskProvider.GetParentFolder(oldPath)));
                }
            }

            var parent = Path.GetDirectoryName(fullPath);
            if (parent.IsNotNullOrWhiteSpace())
            {
                _diskProvider.EnsureFolder(parent);
            }

            _logger.Debug("Writing Movie metadata to: {0}", fullPath);
            _diskProvider.WriteAllText(fullPath, result.Contents);
            _mediaFileAttributeService.SetFilePermissions(fullPath);

            metadata.Hash = hash;
            metadata.RelativePath = result.RelativePath;
            metadata.Extension = Path.GetExtension(fullPath);
            _metadataFileService.Upsert(metadata);
        }

        private void CleanMissingMetadata(Movie movie)
        {
            foreach (var metadataFile in
                     _metadataFileService.GetFilesByMovie(movie.Id))
            {
                var path = Path.Combine(
                    movie.Path,
                    metadataFile.RelativePath);

                if (!_diskProvider.FileExists(path))
                {
                    _metadataFileService.Delete(metadataFile.Id);
                }
            }
        }
    }
}
