using System;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Core.Notifications;
using MimeKit;

namespace MediaVision.Core.Movies.Notifications.Email
{
    public class MovieEmail : MovieNotificationBase<MovieEmailSettings>
    {
        private readonly IMovieSmtpTransport _transport;

        public MovieEmail(IMovieSmtpTransport transport)
        {
            _transport = transport;
        }

        public override string Name => "Email";
        public override string Link => null;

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
            try
            {
                Send("Movie Email Test", null, "Media Vision Movies email notifications are configured.");
                return new ValidationResult();
            }
            catch (Exception)
            {
                // SMTP errors can embed credentials or private server details.
                // Do not expose the caught exception in API validation or logs.
                return new ValidationResult(new[]
                {
                    new ValidationFailure(nameof(MovieEmailSettings.Server), "Unable to send Movie email notification")
                });
            }
        }

        private void Send(string eventName, Movie movie, string description = null)
        {
            var settings = Settings;
            var title = movie == null
                ? eventName
                : $"{movie.Title} ({movie.Year})";

            var body = movie == null ? description ?? eventName : $"{eventName}: {title}";

            if (movie != null && !string.IsNullOrWhiteSpace(movie.ImdbId))
            {
                body += $"{Environment.NewLine}IMDb: {movie.ImdbId}";
            }

            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(settings.From));
            message.To.AddRange((settings.To ?? Array.Empty<string>()).Select(MailboxAddress.Parse));
            message.Cc.AddRange((settings.Cc ?? Array.Empty<string>()).Select(MailboxAddress.Parse));
            message.Bcc.AddRange((settings.Bcc ?? Array.Empty<string>()).Select(MailboxAddress.Parse));
            message.Subject = $"Media Vision Movies: {eventName}";
            message.Body = new TextPart("plain") { Text = body };

            // Sending uses only this Movie provider's persisted configuration.
            _transport.Send(message, settings);
        }
    }
}
