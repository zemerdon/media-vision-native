using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Core.Configuration;
using MediaVision.Core.Localization;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Webhook;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhook : MovieNotificationBase<WebhookSettings>
    {
        private readonly IWebhookProxy _proxy;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IConfigService _configService;
        private readonly ILocalizationService _localizationService;

        public MovieWebhook(
            IWebhookProxy proxy,
            IConfigFileProvider configFileProvider,
            IConfigService configService,
            ILocalizationService localizationService)
        {
            _proxy = proxy;
            _configFileProvider = configFileProvider;
            _configService = configService;
            _localizationService = localizationService;
        }

        public override string Name => "Webhook";
        public override string Link => "https://github.com/zemerdon/media-vision/issues";

        public override void OnGrab(MovieGrabMessage message)
        {
            var remoteMovie = message.RemoteMovie;

            _proxy.SendWebhook(
                new MovieWebhookGrabPayload
                {
                    EventType = WebhookEventType.Grab,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(remoteMovie.Movie),
                    Release = new MovieWebhookRelease(remoteMovie),
                    DownloadClient = message.DownloadClientName,
                    DownloadClientType = message.DownloadClientType,
                    DownloadId = message.DownloadId
                },
                Settings);
        }

        public override void OnDownload(MovieDownloadMessage message)
        {
            var downloadItem = message.TrackedDownload?.DownloadItem;

            _proxy.SendWebhook(
                new MovieWebhookDownloadPayload
                {
                    EventType = WebhookEventType.Download,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(message.Movie),
                    MovieFile = new MovieWebhookFile(message.MovieFile),
                    Release = new MovieWebhookRelease(message.RemoteMovie),
                    IsUpgrade = message.IsUpgrade,
                    DownloadClient = downloadItem?.DownloadClientInfo?.Name,
                    DownloadClientType = downloadItem?.DownloadClientInfo?.Type,
                    DownloadId = downloadItem?.DownloadId
                },
                Settings);
        }

        public override void OnRename(MovieRenameMessage message)
        {
            _proxy.SendWebhook(
                new MovieWebhookRenamePayload
                {
                    EventType = WebhookEventType.Rename,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(message.Movie),
                    RenamedMovieFiles = message.RenamedFiles
                        .Select(file => new MovieWebhookRenamedFile(file))
                        .ToList()
                },
                Settings);
        }

        public override void OnMovieAdded(Movie movie)
        {
            _proxy.SendWebhook(
                new MovieWebhookAddedPayload
                {
                    EventType = WebhookEventType.MovieAdded,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(movie)
                },
                Settings);
        }

        public override void OnMovieDelete(MovieDeleteMessage message)
        {
            _proxy.SendWebhook(
                new MovieWebhookDeletePayload
                {
                    EventType = WebhookEventType.MovieDelete,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(message.Movie),
                    DeletedFiles = message.DeletedFiles
                },
                Settings);
        }

        public override void OnMovieFileDelete(MovieFileDeleteMessage message)
        {
            _proxy.SendWebhook(
                new MovieWebhookFileDeletePayload
                {
                    EventType = WebhookEventType.MovieFileDelete,
                    InstanceName = _configFileProvider.InstanceName,
                    ApplicationUrl = _configService.ApplicationUrl,
                    Movie = new MovieWebhookMovie(message.Movie),
                    MovieFile = new MovieWebhookFile(message.MovieFile),
                    DeleteReason = message.Reason
                },
                Settings);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            _proxy.SendWebhook(
                BuildHealthPayload(
                    WebhookEventType.Health,
                    healthCheck),
                Settings);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            _proxy.SendWebhook(
                BuildHealthPayload(
                    WebhookEventType.HealthRestored,
                    previousCheck),
                Settings);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            _proxy.SendWebhook(
                new WebhookApplicationUpdatePayload
                {
                    EventType = WebhookEventType.ApplicationUpdate,
                    InstanceName = _configFileProvider.InstanceName,
                    Message = updateMessage.Message,
                    PreviousVersion = updateMessage.PreviousVersion.ToString(),
                    NewVersion = updateMessage.NewVersion.ToString()
                },
                Settings);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            try
            {
                _proxy.SendWebhook(
                    new MovieWebhookAddedPayload
                    {
                        EventType = WebhookEventType.Test,
                        InstanceName = _configFileProvider.InstanceName,
                        ApplicationUrl = _configService.ApplicationUrl,
                        Movie = new MovieWebhookMovie
                        {
                            Id = 1,
                            Title = "Test Movie",
                            Year = 2026,
                            ImdbId = "tt0000001",
                            Path = "/movies/Test Movie (2026)"
                        }
                    },
                    Settings);
            }
            catch (WebhookException ex)
            {
                failures.Add(
                    new MediaVisionValidationFailure(
                        "Url",
                        _localizationService.GetLocalizedString(
                            "NotificationsValidationUnableToSendTestMessage",
                            new Dictionary<string, object>
                            {
                                { "exceptionMessage", ex.Message }
                            })));
            }

            return new ValidationResult(failures);
        }

        private WebhookHealthPayload BuildHealthPayload(
            WebhookEventType eventType,
            HealthCheck.HealthCheck healthCheck)
        {
            return new WebhookHealthPayload
            {
                EventType = eventType,
                InstanceName = _configFileProvider.InstanceName,
                Level = healthCheck.Type,
                Message = healthCheck.Message,
                Type = healthCheck.Source.Name,
                WikiUrl = healthCheck.WikiUrl?.ToString()
            };
        }
    }
}
