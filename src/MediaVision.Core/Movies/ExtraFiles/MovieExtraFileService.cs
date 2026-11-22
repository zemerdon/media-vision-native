using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies.ExtraFiles
{
    public interface IMovieExtraFileService
    {
        List<MovieExtraFile> Import(
            Movie movie,
            MovieFile movieFile,
            string sourceFile,
            TransferMode transferMode);

        List<MovieExtraFile> RegisterExisting(
            Movie movie,
            MovieFile movieFile,
            IEnumerable<string> paths);

        List<MovieExtraFile> GetFilesByMovie(int movieId);
        List<MovieExtraFile> GetFilesByMovieFile(int movieFileId);
    }

    public class MovieExtraFileService :
        IMovieExtraFileService,
        IHandle<MovieRenamedEvent>,
        IHandle<MovieFileDeletedEvent>,
        IHandle<MovieDeletedEvent>
    {
        private readonly IMovieExtraFileRepository _repository;
        private readonly IMovieMediaManagementConfigService _configService;
        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IMovieMediaFileAttributeService _mediaFileAttributeService;
        private readonly Logger _logger;

        public MovieExtraFileService(
            IMovieExtraFileRepository repository,
            IMovieMediaManagementConfigService configService,
            IDiskProvider diskProvider,
            IDiskTransferService diskTransferService,
            IMovieMediaFileAttributeService mediaFileAttributeService,
            Logger logger)
        {
            _repository = repository;
            _configService = configService;
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _mediaFileAttributeService = mediaFileAttributeService;
            _logger = logger;
        }

        public List<MovieExtraFile> Import(
            Movie movie,
            MovieFile movieFile,
            string sourceFile,
            TransferMode transferMode)
        {
            var config = _configService.GetConfig() ??
                         MovieMediaManagementConfig.Default;

            if (!config.ImportExtraFiles)
            {
                return new List<MovieExtraFile>();
            }

            var wantedExtensions = ParseExtensions(config.ExtraFileExtensions);
            if (wantedExtensions.Count == 0)
            {
                return new List<MovieExtraFile>();
            }

            var sourceFolder = _diskProvider.GetParentFolder(sourceFile);
            var sourceBase = Path.GetFileNameWithoutExtension(sourceFile);
            var destinationMoviePath = movieFile.Path.IsNotNullOrWhiteSpace()
                ? movieFile.Path
                : Path.Combine(movie.Path, movieFile.RelativePath);
            var destinationFolder = Path.GetDirectoryName(destinationMoviePath);
            var destinationBase = Path.GetFileNameWithoutExtension(destinationMoviePath);
            var imported = new List<MovieExtraFile>();

            foreach (var candidate in _diskProvider.GetFiles(sourceFolder, false))
            {
                if (candidate.PathEquals(sourceFile))
                {
                    continue;
                }

                var extension = Path.GetExtension(candidate);
                if (!wantedExtensions.Contains(extension))
                {
                    continue;
                }

                if (!MatchesMovie(movie, sourceBase, candidate))
                {
                    continue;
                }

                try
                {
                    var tail = BuildDestinationTail(sourceBase, candidate, extension);
                    var destination = Path.Combine(
                        destinationFolder,
                        destinationBase + tail);

                    if (_diskProvider.FileExists(destination))
                    {
                        _logger.Warn(
                            "Movie extra file destination already exists, skipping: {0}",
                            destination);
                        continue;
                    }

                    _logger.Debug(
                        "Importing Movie extra file '{0}' to '{1}' using {2}",
                        candidate,
                        destination,
                        transferMode);

                    _diskTransferService.TransferFile(
                        candidate,
                        destination,
                        transferMode,
                        false);
                    _mediaFileAttributeService.SetFilePermissions(destination);

                    var now = DateTime.UtcNow;
                    var extra = new MovieExtraFile
                    {
                        MovieId = movie.Id,
                        MovieFileId = movieFile.Id,
                        RelativePath = movie.Path.GetRelativePath(destination),
                        Added = now,
                        LastUpdated = now,
                        Extension = tail
                    };

                    var saved = _repository.Insert(extra);
                    imported.Add(saved ?? extra);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Failed to import Movie extra file: {0}", candidate);
                }
            }

            return imported;
        }

        public List<MovieExtraFile> RegisterExisting(
            Movie movie,
            MovieFile movieFile,
            IEnumerable<string> paths)
        {
            var registered = new List<MovieExtraFile>();
            var movieBase = Path.GetFileNameWithoutExtension(
                movieFile.RelativePath);

            foreach (var path in paths ?? Enumerable.Empty<string>())
            {
                if (!_diskProvider.FileExists(path))
                {
                    _logger.Warn(
                        "Movie script extra file does not exist, skipping: {0}",
                        path);
                    continue;
                }

                if (!movie.Path.IsParentPath(path))
                {
                    _logger.Warn(
                        "Movie script extra file is outside the Movie folder, skipping: {0}",
                        path);
                    continue;
                }

                var extension = Path.GetExtension(path);
                if (MediaFileExtensions.Extensions.Contains(extension))
                {
                    _logger.Warn(
                        "Movie script extra file is a media file, skipping: {0}",
                        path);
                    continue;
                }

                var relativePath = movie.Path.GetRelativePath(path);
                var existing = _repository.FindByPath(
                    movie.Id,
                    relativePath);

                if (existing != null)
                {
                    continue;
                }

                var fileName = Path.GetFileName(path);
                var tail = fileName.StartsWith(
                    movieBase,
                    StringComparison.OrdinalIgnoreCase)
                    ? fileName.Substring(movieBase.Length)
                    : extension;

                var now = DateTime.UtcNow;
                var extra = new MovieExtraFile
                {
                    MovieId = movie.Id,
                    MovieFileId = movieFile.Id,
                    RelativePath = relativePath,
                    Added = now,
                    LastUpdated = now,
                    Extension = tail
                };

                _mediaFileAttributeService.SetFilePermissions(path);
                var saved = _repository.Insert(extra);
                registered.Add(saved ?? extra);
            }

            return registered;
        }

        public List<MovieExtraFile> GetFilesByMovie(int movieId)
        {
            return _repository.GetFilesByMovie(movieId);
        }

        public List<MovieExtraFile> GetFilesByMovieFile(int movieFileId)
        {
            return _repository.GetFilesByMovieFile(movieFileId);
        }

        public void Handle(MovieRenamedEvent message)
        {
            foreach (var renamed in message.RenamedFiles)
            {
                var oldBase = Path.GetFileNameWithoutExtension(
                    renamed.PreviousRelativePath);
                var newMoviePath = renamed.MovieFile.Path.IsNotNullOrWhiteSpace()
                    ? renamed.MovieFile.Path
                    : Path.Combine(
                        message.Movie.Path,
                        renamed.MovieFile.RelativePath);
                var newFolder = Path.GetDirectoryName(newMoviePath);
                var newBase = Path.GetFileNameWithoutExtension(newMoviePath);

                foreach (var extra in _repository.GetFilesByMovieFile(
                             renamed.MovieFile.Id))
                {
                    var currentPath = Path.Combine(
                        message.Movie.Path,
                        extra.RelativePath);

                    if (!_diskProvider.FileExists(currentPath))
                    {
                        continue;
                    }

                    var currentName = Path.GetFileName(currentPath);
                    var tail = currentName.StartsWith(
                        oldBase,
                        StringComparison.OrdinalIgnoreCase)
                        ? currentName.Substring(oldBase.Length)
                        : extra.Extension;

                    var newPath = Path.Combine(
                        newFolder,
                        newBase + tail);

                    if (!newPath.PathNotEquals(currentPath))
                    {
                        continue;
                    }

                    if (_diskProvider.FileExists(newPath))
                    {
                        _logger.Warn(
                            "Movie extra file rename destination already exists, skipping: {0}",
                            newPath);
                        continue;
                    }

                    _diskProvider.MoveFile(currentPath, newPath);
                    extra.RelativePath =
                        message.Movie.Path.GetRelativePath(newPath);
                    extra.Extension = tail;
                    extra.LastUpdated = DateTime.UtcNow;
                    _repository.Update(extra);
                }
            }
        }

        public void Handle(MovieFileDeletedEvent message)
        {
            _repository.DeleteForMovieFile(message.MovieFile.Id);
        }

        public void Handle(MovieDeletedEvent message)
        {
            _repository.DeleteForMovies(new List<int> { message.Movie.Id });
        }

        private static HashSet<string> ParseExtensions(string value)
        {
            return (value ?? string.Empty)
                .Split(
                    new[] { ',' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(extension => extension.Trim(' ', '.'))
                .Where(extension => extension.IsNotNullOrWhiteSpace())
                .Select(extension => "." + extension)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static bool MatchesMovie(
            Movie movie,
            string sourceBase,
            string candidate)
        {
            var candidateBase = Path.GetFileNameWithoutExtension(candidate);

            if (candidateBase.StartsWith(
                    sourceBase,
                    StringComparison.OrdinalIgnoreCase) &&
                (candidateBase.Length == sourceBase.Length ||
                 !char.IsLetterOrDigit(candidateBase[sourceBase.Length])))
            {
                return true;
            }

            var parsed = MovieTitleParser.ParseTitle(
                Path.GetFileName(candidate));

            return parsed != null &&
                   parsed.Year == movie.Year &&
                   parsed.MovieTitle.CleanMovieTitle().Equals(
                       movie.Title.CleanMovieTitle(),
                       StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildDestinationTail(
            string sourceBase,
            string candidate,
            string extension)
        {
            var candidateBase = Path.GetFileNameWithoutExtension(candidate);
            var suffix = candidateBase.StartsWith(
                sourceBase,
                StringComparison.OrdinalIgnoreCase)
                ? candidateBase.Substring(sourceBase.Length)
                : string.Empty;

            var destinationExtension = extension.Equals(
                ".nfo",
                StringComparison.OrdinalIgnoreCase)
                ? ".nfo-orig"
                : extension;

            return suffix + destinationExtension;
        }
    }
}
