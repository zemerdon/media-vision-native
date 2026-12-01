using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public interface IRenameMovieFileService
    {
        List<RenameMovieFilePreview> GetRenamePreviews(int movieId);
        List<MovieFile> RenameMovie(int movieId);
        List<MovieFile> RenameFiles(int movieId, List<int> movieFileIds);
    }

    public class RenameMovieFileService : IRenameMovieFileService
    {
        private readonly IMovieService _movieService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMoveMovieFiles _movieFileMover;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IDiskProvider _diskProvider;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public RenameMovieFileService(
            IMovieService movieService,
            IMovieFileService movieFileService,
            IMoveMovieFiles movieFileMover,
            IMoviePathBuilder moviePathBuilder,
            IDiskProvider diskProvider,
            IEventAggregator eventAggregator,
            Logger logger)
        {
            _movieService = movieService;
            _movieFileService = movieFileService;
            _movieFileMover = movieFileMover;
            _moviePathBuilder = moviePathBuilder;
            _diskProvider = diskProvider;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public List<RenameMovieFilePreview> GetRenamePreviews(int movieId)
        {
            var movie = _movieService.GetMovie(movieId);

            return _movieFileService.GetFilesByMovie(movieId)
                .Select(file => GetPreview(movie, file))
                .Where(preview => preview != null)
                .ToList();
        }

        public List<MovieFile> RenameMovie(int movieId)
        {
            var ids = _movieFileService.GetFilesByMovie(movieId)
                .Select(file => file.Id)
                .ToList();

            return RenameFiles(movieId, ids);
        }

        public List<MovieFile> RenameFiles(int movieId, List<int> movieFileIds)
        {
            var movie = _movieService.GetMovie(movieId);
            var selectedIds = movieFileIds?.ToHashSet() ?? new HashSet<int>();
            var files = _movieFileService.GetFilesByMovie(movieId)
                .Where(file => selectedIds.Contains(file.Id))
                .ToList();
            var renamed = new List<MovieFile>();
            var renamedEvents = new List<RenamedMovieFile>();

            foreach (var movieFile in files)
            {
                var previousPath = movieFile.Path.IsNotNullOrWhiteSpace()
                    ? movieFile.Path
                    : Path.Combine(movie.Path, movieFile.RelativePath);

                try
                {
                    var previousRelativePath = movieFile.RelativePath;
                    _movieFileMover.MoveMovieFile(movieFile, movie);
                    _movieFileService.Update(movieFile);
                    renamed.Add(movieFile);
                    renamedEvents.Add(new RenamedMovieFile
                    {
                        MovieFile = movieFile,
                        PreviousPath = previousPath,
                        PreviousRelativePath = previousRelativePath
                    });
                }
                catch (SameFilenameException)
                {
                    _logger.Debug("Movie file already has the requested name: {0}", previousPath);
                }
                catch (FileAlreadyExistsException ex)
                {
                    _logger.Warn(
                        "Movie file not renamed because destination already exists: {0}",
                        ex.Filename);
                }
            }

            if (renamed.Any())
            {
                _diskProvider.RemoveEmptySubfolders(movie.Path);
                _eventAggregator.PublishEvent(new MovieRenamedEvent(movie, renamedEvents));
            }

            return renamed;
        }

        private RenameMovieFilePreview GetPreview(Movie movie, MovieFile file)
        {
            var currentPath = file.Path.IsNotNullOrWhiteSpace()
                ? file.Path
                : Path.Combine(movie.Path, file.RelativePath);
            var newPath = _moviePathBuilder.BuildFilePath(movie, file);

            if (currentPath.PathEquals(newPath, StringComparison.Ordinal))
            {
                return null;
            }

            return new RenameMovieFilePreview
            {
                MovieId = movie.Id,
                MovieFileId = file.Id,
                ExistingPath = movie.Path.GetRelativePath(currentPath),
                NewPath = movie.Path.GetRelativePath(newPath)
            };
        }
    }
}
