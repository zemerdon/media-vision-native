using MediaVision.Core.Notifications;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Notifications
{
    public interface IMovieNotification : IProvider
    {
        string Link { get; }

        void OnGrab(MovieGrabMessage message);
        void OnDownload(MovieDownloadMessage message);
        void OnRename(MovieRenameMessage message);
        void OnMovieAdded(Movie movie);
        void OnMovieDelete(MovieDeleteMessage message);
        void OnMovieFileDelete(MovieFileDeleteMessage message);
        void OnHealthIssue(HealthCheck.HealthCheck healthCheck);
        void OnHealthRestored(HealthCheck.HealthCheck previousCheck);
        void OnApplicationUpdate(ApplicationUpdateMessage updateMessage);

        bool SupportsOnGrab { get; }
        bool SupportsOnDownload { get; }
        bool SupportsOnUpgrade { get; }
        bool SupportsOnRename { get; }
        bool SupportsOnMovieAdded { get; }
        bool SupportsOnMovieDelete { get; }
        bool SupportsOnMovieFileDelete { get; }
        bool SupportsOnMovieFileDeleteForUpgrade { get; }
        bool SupportsOnHealthIssue { get; }
        bool SupportsOnHealthRestored { get; }
        bool SupportsOnApplicationUpdate { get; }
    }
}
