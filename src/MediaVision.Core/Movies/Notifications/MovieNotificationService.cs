using System;
using System.Linq;
using MediaVision.Core.Download;
using MediaVision.Core.HealthCheck;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Notifications;
using MediaVision.Core.Update.History.Events;
using NLog;

namespace MediaVision.Core.Movies.Notifications
{
    public class MovieNotificationService :
        IHandle<MovieGrabbedEvent>,
        IHandle<MovieDownloadCompletedEvent>,
        IHandle<MovieAddedEvent>,
        IHandle<MovieDeletedEvent>,
        IHandle<MovieRenamedEvent>,
        IHandle<MovieFileDeletedEvent>,
        IHandle<HealthCheckFailedEvent>,
        IHandle<HealthCheckRestoredEvent>,
        IHandle<UpdateInstalledEvent>
    {
        private readonly IMovieNotificationFactory _factory;
        private readonly IMovieNotificationStatusService _statusService;
        private readonly IMovieService _movieService;
        private readonly Logger _logger;

        public MovieNotificationService(
            IMovieNotificationFactory factory,
            IMovieNotificationStatusService statusService,
            IMovieService movieService,
            Logger logger)
        {
            _factory = factory;
            _statusService = statusService;
            _movieService = movieService;
            _logger = logger;
        }

        public void Handle(MovieGrabbedEvent message)
        {
            var notificationMessage = new MovieGrabMessage
            {
                RemoteMovie = message.Movie,
                DownloadClientType = message.DownloadClient,
                DownloadClientName = message.DownloadClientName,
                DownloadId = message.DownloadId
            };

            Send(
                _factory.OnGrabEnabled(),
                notification => notification.OnGrab(notificationMessage),
                "OnGrab",
                message.Movie.Movie);
        }

        public void Handle(MovieDownloadCompletedEvent message)
        {
            var movie = _movieService.GetMovie(message.MovieId);
            var notificationMessage = new MovieDownloadMessage
            {
                Movie = movie,
                RemoteMovie = message.TrackedDownload.RemoteMovie,
                MovieFile = message.MovieFile,
                TrackedDownload = message.TrackedDownload,
                IsUpgrade = message.IsUpgrade
            };

            Send(
                _factory.OnDownloadEnabled(),
                notification =>
                {
                    var definition =
                        (MovieNotificationDefinition)notification.Definition;

                    if (!notificationMessage.IsUpgrade || definition.OnUpgrade)
                    {
                        notification.OnDownload(notificationMessage);
                    }
                },
                "OnDownload",
                movie);
        }

        public void Handle(MovieAddedEvent message)
        {
            Send(
                _factory.OnMovieAddedEnabled(),
                notification => notification.OnMovieAdded(message.Movie),
                "OnMovieAdded",
                message.Movie);
        }

        public void Handle(MovieDeletedEvent message)
        {
            var deleteMessage = new MovieDeleteMessage
            {
                Movie = message.Movie,
                DeletedFiles = message.DeleteFiles
            };

            Send(
                _factory.OnMovieDeleteEnabled(),
                notification => notification.OnMovieDelete(deleteMessage),
                "OnMovieDelete",
                message.Movie);
        }

        public void Handle(MovieRenamedEvent message)
        {
            var renameMessage = new MovieRenameMessage
            {
                Movie = message.Movie,
                RenamedFiles = message.RenamedFiles
            };

            Send(
                _factory.OnRenameEnabled(),
                notification => notification.OnRename(renameMessage),
                "OnRename",
                message.Movie);
        }

        public void Handle(MovieFileDeletedEvent message)
        {
            var movie = _movieService.GetMovie(message.MovieFile.MovieId);
            var deleteMessage = new MovieFileDeleteMessage
            {
                Movie = movie,
                MovieFile = message.MovieFile,
                Reason = message.Reason
            };

            Send(
                _factory.OnMovieFileDeleteEnabled(),
                notification =>
                {
                    var definition =
                        (MovieNotificationDefinition)notification.Definition;

                    if (message.Reason != DeleteMediaFileReason.Upgrade ||
                        definition.OnMovieFileDeleteForUpgrade)
                    {
                        notification.OnMovieFileDelete(deleteMessage);
                    }
                },
                "OnMovieFileDelete",
                movie);
        }

        public void Handle(HealthCheckFailedEvent message)
        {
            Send(
                _factory.OnHealthIssueEnabled(),
                notification =>
                {
                    var definition =
                        (MovieNotificationDefinition)notification.Definition;

                    if (message.HealthCheck.Type == HealthCheckResult.Error ||
                        (message.HealthCheck.Type == HealthCheckResult.Warning &&
                         definition.IncludeHealthWarnings))
                    {
                        notification.OnHealthIssue(message.HealthCheck);
                    }
                },
                "OnHealthIssue");
        }

        public void Handle(HealthCheckRestoredEvent message)
        {
            Send(
                _factory.OnHealthRestoredEnabled(),
                notification =>
                    notification.OnHealthRestored(message.PreviousCheck),
                "OnHealthRestored");
        }

        public void Handle(UpdateInstalledEvent message)
        {
            var updateMessage = new ApplicationUpdateMessage
            {
                Message =
                    $"Media Vision updated from {message.PreviousVerison} to {message.NewVersion}",
                PreviousVersion = message.PreviousVerison,
                NewVersion = message.NewVersion
            };

            Send(
                _factory.OnApplicationUpdateEnabled(),
                notification =>
                    notification.OnApplicationUpdate(updateMessage),
                "OnApplicationUpdate");
        }

        private bool ShouldHandleMovie(IMovieNotification notification, Movie movie)
        {
            var definition = (MovieNotificationDefinition)notification.Definition;

            if (definition.Tags == null || definition.Tags.Count == 0)
            {
                return true;
            }

            if (movie.Tags != null && definition.Tags.Intersect(movie.Tags).Any())
            {
                return true;
            }

            _logger.Debug(
                "Movie notification {0} does not have any intersecting tags with {1}; notification will not be sent.",
                definition.Name,
                movie.Title);
            return false;
        }

        private void Send(
            System.Collections.Generic.IEnumerable<IMovieNotification> notifications,
            Action<IMovieNotification> action,
            string eventName,
            Movie movie = null)
        {
            foreach (var notification in notifications)
            {
                if (movie != null && !ShouldHandleMovie(notification, movie))
                {
                    continue;
                }

                try
                {
                    action(notification);
                    _statusService.RecordSuccess(notification.Definition.Id);
                }
                catch (Exception ex)
                {
                    _statusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(
                        ex,
                        "Unable to send Movie {0} notification to: {1}",
                        eventName,
                        notification.Definition.Name);
                }
            }
        }
    }
}
