using FluentValidation.Results;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Ntfy;

namespace MediaVision.Core.Movies.Notifications.Ntfy
{
    // Only the wire transport is shared with Series; Movie configuration is
    // recreated from this Movie provider and cannot inherit Series state.
    public class MovieNtfy : MovieNotificationBase<MovieNtfySettings>
    {
        private readonly INtfyProxy _proxy;

        public MovieNtfy(INtfyProxy proxy)
        {
            _proxy = proxy;
        }

        public override string Name => "ntfy";
        public override string Link => "https://ntfy.sh/";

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

        public override void OnApplicationUpdate(ApplicationUpdateMessage message)
        {
            Send("Media Vision Updated", null, message.Message);
        }

        public override ValidationResult Test()
        {
            var failure = _proxy.Test(ToTransportSettings());
            return failure == null
                ? new ValidationResult()
                : new ValidationResult(new[] { failure });
        }

        private NtfySettings ToTransportSettings()
        {
            var source = Settings;
            return new NtfySettings
            {
                ServerUrl = source.ServerUrl,
                AccessToken = source.AccessToken,
                UserName = source.UserName,
                Password = source.Password,
                Priority = source.Priority,
                Topics = source.Topics,
                Tags = source.Tags,
                ClickUrl = source.ClickUrl,
                Headers = source.Headers
            };
        }

        private void Send(string eventName, Movie movie, string detail = null)
        {
            var body = movie == null
                ? detail ?? eventName
                : $"{movie.Title} ({movie.Year})";
            _proxy.SendNotification($"Media Vision Movies: {eventName}", body, ToTransportSettings());
        }
    }
}
