using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.MediaManagement;
using NLog;

namespace MediaVision.Core.MediaFiles.MediaInfo
{
    public interface IMovieUpdateMediaInfo
    {
        bool Update(MovieFile movieFile, Movie movie);
        bool UpdateMediaInfo(MovieFile movieFile, Movie movie);
    }

    public class MovieUpdateMediaInfoService :
        IMovieUpdateMediaInfo,
        IHandle<MovieScannedEvent>,
        IHandle<MovieDownloadCompletedEvent>
    {
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieFileService _movieFileService;
        private readonly IVideoFileInfoReader _videoFileInfoReader;
        private readonly IMovieMediaManagementConfigService _configService;
        private readonly IMovieService _movieService;
        private readonly Logger _logger;

        public MovieUpdateMediaInfoService(
            IDiskProvider diskProvider,
            IMovieFileService movieFileService,
            IVideoFileInfoReader videoFileInfoReader,
            IMovieMediaManagementConfigService configService,
            IMovieService movieService,
            Logger logger)
        {
            _diskProvider = diskProvider;
            _movieFileService = movieFileService;
            _videoFileInfoReader = videoFileInfoReader;
            _configService = configService;
            _movieService = movieService;
            _logger = logger;
        }

        public void Handle(MovieScannedEvent message)
        {
            if (!IsEnabled())
            {
                _logger.Debug("Movie MediaInfo analysis is disabled");
                return;
            }

            var movieFiles = message.MovieFiles ?? [];

            foreach (var movieFile in movieFiles.Where(file =>
                         file.MediaInfo == null ||
                         file.MediaInfo.SchemaRevision <
                         VideoFileInfoReader.MINIMUM_MEDIA_INFO_SCHEMA_REVISION))
            {
                UpdateMediaInfo(movieFile, message.Movie);
            }
        }

        public void Handle(MovieDownloadCompletedEvent message)
        {
            if (!IsEnabled() || message?.MovieFile == null)
            {
                return;
            }

            var movie = _movieService.GetMovie(message.MovieId);
            UpdateMediaInfo(message.MovieFile, movie);
        }

        public bool Update(MovieFile movieFile, Movie movie)
        {
            if (!IsEnabled())
            {
                _logger.Debug("Movie MediaInfo analysis is disabled");
                return false;
            }

            return UpdateMediaInfo(movieFile, movie);
        }

        public bool UpdateMediaInfo(MovieFile movieFile, Movie movie)
        {
            var path = movieFile.Path.IsNotNullOrWhiteSpace()
                ? movieFile.Path
                : Path.Combine(movie.Path, movieFile.RelativePath);

            if (!_diskProvider.FileExists(path))
            {
                _logger.Debug("Can't update Movie MediaInfo because '{0}' does not exist", path);
                return false;
            }

            var updatedMediaInfo = _videoFileInfoReader.GetMediaInfo(path);
            if (updatedMediaInfo == null)
            {
                return false;
            }

            movieFile.MediaInfo = updatedMediaInfo;

            if (movieFile.Id != 0)
            {
                _movieFileService.Update(movieFile);
            }

            _logger.Debug("Updated Movie MediaInfo for '{0}'", path);
            return true;
        }

        private bool IsEnabled()
        {
            return (_configService.GetConfig() ?? MovieMediaManagementConfig.Default)
                .EnableMediaInfo;
        }
    }
}
