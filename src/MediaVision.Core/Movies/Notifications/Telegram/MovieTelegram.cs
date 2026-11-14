using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using MediaVision.Core.Configuration;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Telegram;

namespace MediaVision.Core.Movies.Notifications.Telegram
{
    // Movie notification definitions and settings never read Series state.
    // ITelegramProxy is a shared transport implementation, not a settings fallback.
    public class MovieTelegram : MovieNotificationBase<MovieTelegramSettings>
    {
        private static readonly Regex ImdbIdPattern = new(@"^tt[0-9]{7,10}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly ITelegramProxy _proxy;
        private readonly IConfigFileProvider _configFileProvider;

        public MovieTelegram(ITelegramProxy proxy, IConfigFileProvider configFileProvider)
        {
            _proxy = proxy;
            _configFileProvider = configFileProvider;
        }

        public override string Name => "Telegram";
        public override string Link => "https://telegram.org/";

        public override void OnGrab(MovieGrabMessage message)
        {
            Send("Movie Grabbed", message.RemoteMovie?.Movie);
        }

        public override void OnDownload(MovieDownloadMessage message)
        {
            Send(message.IsUpgrade ? "Movie Upgraded" : "Movie Downloaded", message.Movie);
        }

        public override void OnRename(MovieRenameMessage message)
        {
            Send("Movie Renamed", message.Movie);
        }

        public override void OnMovieAdded(Movie movie)
        {
            Send("Movie Added", movie);
        }

        public override void OnMovieDelete(MovieDeleteMessage message)
        {
            Send("Movie Deleted", message.Movie);
        }

        public override void OnMovieFileDelete(MovieFileDeleteMessage message)
        {
            Send("Movie File Deleted", message.Movie);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            Send("Health Issue", null, healthCheck.Message);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            Send("Health Restored", null, previousCheck.Message);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            Send("Media Vision Updated", null, updateMessage.Message);
        }

        public override ValidationResult Test()
        {
            var failure = _proxy.Test(ToTransportSettings());
            return failure == null
                ? new ValidationResult()
                : new ValidationResult(new[] { failure });
        }

        private TelegramSettings ToTransportSettings()
        {
            // The transport input is recreated from this Movie instance's settings
            // and never retrieves or inherits any Series provider configuration.
            var settings = Settings;
            return new TelegramSettings
            {
                BotToken = settings.BotToken,
                ChatId = settings.ChatId,
                TopicId = settings.TopicId,
                SendSilently = settings.SendSilently,
                IncludeAppNameInTitle = settings.IncludeAppNameInTitle,
                IncludeInstanceNameInTitle = settings.IncludeInstanceNameInTitle
            };
        }

        private void Send(string eventName, Movie movie, string description = null)
        {
            var settings = Settings;
            var title = settings.IncludeAppNameInTitle ? $"Media Vision Movies: {eventName}" : eventName;

            if (settings.IncludeInstanceNameInTitle)
            {
                title += $" - {_configFileProvider.InstanceName}";
            }

            var body = movie == null
                ? description ?? eventName
                : $"{movie.Title} ({movie.Year})";

            var links = new List<NotificationMetadataLink>();

            if (movie != null && !string.IsNullOrWhiteSpace(movie.ImdbId) && ImdbIdPattern.IsMatch(movie.ImdbId))
            {
                links.Add(new NotificationMetadataLink(
                    MetadataLinkType.Imdb,
                    "IMDb",
                    $"https://www.imdb.com/title/{movie.ImdbId}/"));
            }

            _proxy.SendNotification(title, body, links, ToTransportSettings());
        }
    }
}
