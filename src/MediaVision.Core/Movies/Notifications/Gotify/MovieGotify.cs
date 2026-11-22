using System;
using System.Linq;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Gotify;

namespace MediaVision.Core.Movies.Notifications.Gotify
{
    // Transport reuse is permitted; only Movie-owned configuration is loaded.
    public class MovieGotify : MovieNotificationBase<MovieGotifySettings>
    {
        private static readonly Regex ImdbIdPattern = new(@"^tt[0-9]{7,10}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly IGotifyProxy _proxy;

        public MovieGotify(IGotifyProxy proxy)
        {
            _proxy = proxy;
        }

        public override string Name => "Gotify";
        public override string Link => "https://gotify.net/";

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

        public override void OnHealthIssue(HealthCheck.HealthCheck check)
        {
            Send("Health Issue", null, check.Message);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck check)
        {
            Send("Health Restored", null, check.Message);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage update)
        {
            Send("Media Vision Updated", null, update.Message);
        }

        public override ValidationResult Test()
        {
            try
            {
                Send("Movie Notification Test", null, "This is a Media Vision Movies test message");
                return new ValidationResult();
            }
            catch (Exception)
            {
                // Do not put URLs, credentials or response bodies into user-facing validation.
                return new ValidationResult(new[]
                {
                    new ValidationFailure(nameof(MovieGotifySettings.Server), "Unable to send Movie Gotify test notification")
                });
            }
        }

        private GotifySettings ToTransportSettings()
        {
            return new GotifySettings
            {
                Server = Settings.Server,
                AppToken = Settings.AppToken,
                Priority = Settings.Priority
            };
        }

        private void Send(string eventName, Movie movie, string description = null)
        {
            var settings = Settings;
            var payload = new GotifyMessage
            {
                Title = $"Media Vision Movies: {eventName}",
                Message = movie == null ? description ?? eventName : $"{movie.Title} ({movie.Year})",
                Priority = settings.Priority
            };

            var markdown = false;

            if (movie != null && settings.IncludeImdbLink &&
                !string.IsNullOrWhiteSpace(movie.ImdbId) && ImdbIdPattern.IsMatch(movie.ImdbId))
            {
                var link = $"https://www.imdb.com/title/{movie.ImdbId}/";
                payload.Message += $"\n[IMDb]({link})";
                payload.SetClickUrl(link);
                markdown = true;
            }

            if (movie != null && settings.IncludePoster)
            {
                var poster = movie.Images?.FirstOrDefault(image => image.CoverType == MediaCoverTypes.Poster)?.RemoteUrl;

                if (Uri.TryCreate(poster, UriKind.Absolute, out var uri) &&
                    uri.Scheme == Uri.UriSchemeHttps)
                {
                    payload.Message += $"\n![Movie poster]({uri.AbsoluteUri})";
                    payload.SetImage(uri.AbsoluteUri);
                    markdown = true;
                }
            }

            payload.SetContentType(markdown);
            _proxy.SendNotification(payload, ToTransportSettings());
        }
    }
}
