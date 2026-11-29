using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles.Commands;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public interface IMovieDiskScanService
    {
        List<MovieFile> Scan(Movie movie);
        string[] GetVideoFiles(string path, bool allDirectories = true);
    }

    public class MovieDiskScanService : IMovieDiskScanService, IExecute<RescanMovieCommand>
    {
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieService _movieService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMovieCustomFormatCalculationService _customFormatCalculationService;
        private readonly IMovieMediaManagementConfigService _mediaManagementConfigService;
        private readonly IMovieMediaFileAttributeService _mediaFileAttributeService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public MovieDiskScanService(
            IDiskProvider diskProvider,
            IMovieFileService movieFileService,
            IMovieService movieService,
            IMovieRootFolderService rootFolderService,
            IMovieCustomFormatCalculationService customFormatCalculationService,
            IMovieMediaManagementConfigService mediaManagementConfigService,
            IMovieMediaFileAttributeService mediaFileAttributeService,
            IEventAggregator eventAggregator,
            Logger logger)
        {
            _diskProvider = diskProvider;
            _movieFileService = movieFileService;
            _movieService = movieService;
            _rootFolderService = rootFolderService;
            _customFormatCalculationService = customFormatCalculationService;
            _mediaManagementConfigService = mediaManagementConfigService;
            _mediaFileAttributeService = mediaFileAttributeService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public List<MovieFile> Scan(Movie movie)
        {
            lock (MovieFolderPathGate.Sync)
            {
                var current = _movieService.GetMovie(movie.Id);
                if (current != null)
                {
                    movie = current;
                }

                return ScanCurrentPath(movie);
            }
        }

        private List<MovieFile> ScanCurrentPath(Movie movie)
        {
            var existingFiles = _movieFileService.GetFilesByMovie(movie.Id);

            if (movie.Path.IsNullOrWhiteSpace())
            {
                _logger.Warn("Movie {0} has no library path; skipping disk scan.", movie.Title);
                return existingFiles;
            }

            var rootPath = _rootFolderService.GetBestRootFolderPath(movie.Path);
            if (rootPath.IsNullOrWhiteSpace() || !_diskProvider.FolderExists(rootPath))
            {
                _logger.Warn("Movie root folder for {0} is unavailable; preserving existing MovieFile rows.", movie.Title);
                return existingFiles;
            }

            var mediaManagementConfig = _mediaManagementConfigService.GetConfig() ?? MovieMediaManagementConfig.Default;

            if (!_diskProvider.FolderExists(movie.Path))
            {
                foreach (var existing in existingFiles)
                {
                    _movieFileService.Delete(existing.Id, DeleteMediaFileReason.MissingFromDisk);
                }

                if (mediaManagementConfig.CreateEmptyMovieFolders &&
                    !mediaManagementConfig.DeleteEmptyFolders)
                {
                    _logger.Info(
                        "Creating missing Movie folder for {0}: {1}",
                        movie.Title,
                        movie.Path);
                    _diskProvider.CreateFolder(movie.Path);
                    _mediaFileAttributeService.SetFolderPermissions(movie.Path);
                }
                else if (mediaManagementConfig.CreateEmptyMovieFolders)
                {
                    _logger.Debug(
                        "Not creating missing Movie folder for {0} because Movie empty-folder deletion is enabled.",
                        movie.Title);
                }
                else
                {
                    _logger.Info(
                        "Movie folder does not exist for {0}; stale MovieFile rows removed and folder creation is disabled.",
                        movie.Title);
                }

                var missingFolderFiles = new List<MovieFile>();

                _eventAggregator.PublishEvent(
                    new MovieScannedEvent(movie, missingFolderFiles));

                return missingFolderFiles;
            }

            var diskFiles = GetVideoFiles(movie.Path, true).ToList();
            var existingPaths = existingFiles.ToDictionary(
                file => Path.Combine(movie.Path, file.RelativePath),
                file => file,
                PathEqualityComparer.Instance);

            foreach (var existing in existingFiles)
            {
                var fullPath = Path.Combine(movie.Path, existing.RelativePath);
                if (!diskFiles.Contains(fullPath, PathEqualityComparer.Instance))
                {
                    _logger.Info("Removing stale MovieFile row for missing library file: {0}", fullPath);
                    _movieFileService.Delete(existing.Id, DeleteMediaFileReason.MissingFromDisk);
                }
            }

            foreach (var diskFile in diskFiles)
            {
                if (existingPaths.TryGetValue(diskFile, out var existing))
                {
                    UpdateExistingFile(existing, movie, diskFile);
                    continue;
                }

                AddExistingLibraryFile(movie, diskFile);
            }

            var scannedFiles = _movieFileService.GetFilesByMovie(movie.Id);

            if (mediaManagementConfig.DeleteEmptyFolders &&
                scannedFiles.Count == 0 &&
                !_diskProvider.GetFiles(movie.Path, true).Any() &&
                !_diskProvider.GetDirectories(movie.Path).Any())
            {
                _logger.Info("Deleting empty Movie folder: {0}", movie.Path);
                _diskProvider.DeleteFolder(movie.Path, false);
            }

            _eventAggregator.PublishEvent(
                new MovieScannedEvent(movie, scannedFiles));
            return scannedFiles;
        }

        public string[] GetVideoFiles(string path, bool allDirectories = true)
        {
            if (!_diskProvider.FolderExists(path))
            {
                return Array.Empty<string>();
            }

            return _diskProvider.GetFiles(path, allDirectories)
                .Where(file => MediaFileExtensions.Extensions.Contains(Path.GetExtension(file)))
                .Where(file => !IsExcludedExtra(moviePath: path, file))
                .ToArray();
        }

        private MovieFile AddExistingLibraryFile(Movie movie, string path)
        {
            var parsed = MovieTitleParser.ParseTitle(Path.GetFileName(path));
            var quality = parsed?.Quality ?? new QualityModel();
            var size = _diskProvider.GetFileSize(path);

            var remoteMovie = new RemoteMovie
            {
                Movie = movie,
                ParsedMovieInfo = parsed ?? new ParsedMovieInfo
                {
                    MovieTitle = movie.Title,
                    OriginalTitle = movie.OriginalTitle,
                    ReleaseTitle = Path.GetFileNameWithoutExtension(path),
                    Year = movie.Year,
                    ImdbId = movie.ImdbId,
                    Quality = quality
                },
                Languages = parsed?.Languages ?? new List<MediaVision.Core.Languages.Language>()
            };

            var customFormats = _customFormatCalculationService.ParseCustomFormat(remoteMovie, size);
            var relativePath = movie.Path.GetRelativePath(path);

            _logger.Info("Registering existing Movie library file: {0}", path);

            return _movieFileService.Add(new MovieFile
            {
                MovieId = movie.Id,
                RelativePath = relativePath,
                Path = path,
                Size = size,
                DateAdded = DateTime.UtcNow,
                OriginalFilePath = path,
                SourceTitle = parsed?.ReleaseTitle ?? Path.GetFileNameWithoutExtension(path),
                DownloadId = string.Empty,
                Quality = quality,
                Edition = parsed?.Edition,
                ReleaseGroup = parsed?.ReleaseGroup,
                Languages = parsed?.Languages ?? new List<MediaVision.Core.Languages.Language>(),
                CustomFormatIds = customFormats.Select(format => format.Id).ToList()
            });
        }

        private void UpdateExistingFile(MovieFile movieFile, Movie movie, string path)
        {
            var size = _diskProvider.GetFileSize(path);
            if (movieFile.Size == size && movieFile.Quality != null)
            {
                return;
            }

            var parsed = MovieTitleParser.ParseTitle(Path.GetFileName(path));
            movieFile.Path = path;
            movieFile.Size = size;
            movieFile.Quality = parsed?.Quality ?? movieFile.Quality ?? new QualityModel();
            movieFile.Edition = parsed?.Edition;
            movieFile.ReleaseGroup = parsed?.ReleaseGroup ?? movieFile.ReleaseGroup;

            // Never erase a known language because a scan lacks a language
            // token; stored release flags are not recoverable from paths.
            if (parsed?.Languages?.Count > 0)
            {
                movieFile.Languages = parsed.Languages;
            }

            movieFile.SourceTitle = parsed?.ReleaseTitle ?? movieFile.SourceTitle ?? Path.GetFileNameWithoutExtension(path);
            movieFile.OriginalFilePath = movieFile.OriginalFilePath.IsNotNullOrWhiteSpace()
                ? movieFile.OriginalFilePath
                : path;

            var formats = _customFormatCalculationService.ParseCustomFormat(movieFile, movie);
            movieFile.CustomFormatIds = formats.Select(format => format.Id).ToList();
            _movieFileService.Update(movieFile);
        }

        private static bool IsExcludedExtra(string moviePath, string file)
        {
            var relative = moviePath.GetRelativePath(file);
            var segments = relative.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            return segments.Any(segment =>
                segment.Equals("extras", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("extrafanart", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("behind the scenes", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("deleted scenes", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("featurettes", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("interviews", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("other", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("scenes", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("samples", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("shorts", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("trailers", StringComparison.OrdinalIgnoreCase));
        }

        public void Execute(RescanMovieCommand message)
        {
            if (message.MovieId.HasValue)
            {
                Scan(_movieService.GetMovie(message.MovieId.Value));
                return;
            }

            foreach (var movie in _movieService.GetAllMovies())
            {
                Scan(movie);
            }
        }
    }
}
