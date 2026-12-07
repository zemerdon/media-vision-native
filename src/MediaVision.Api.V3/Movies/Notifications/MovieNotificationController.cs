using MediaVision.Core.Movies.Notifications;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V3.Movies.Notifications
{
    [V3ApiController("movie/connection")]
    public class MovieNotificationController :
        ProviderControllerBase<
            MovieNotificationResource,
            MovieNotificationBulkResource,
            IMovieNotification,
            MovieNotificationDefinition>
    {
        protected override bool IsSupportedProvider(string implementation)
        {
            return false;
        }

        public static readonly MovieNotificationResourceMapper ResourceMapper =
            new();
        public static readonly MovieNotificationBulkResourceMapper BulkResourceMapper =
            new();

        public MovieNotificationController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieNotificationFactory notificationFactory)
            : base(
                signalRBroadcaster,
                notificationFactory,
                "movie/connection",
                ResourceMapper,
                BulkResourceMapper)
        {
        }
    }
}
