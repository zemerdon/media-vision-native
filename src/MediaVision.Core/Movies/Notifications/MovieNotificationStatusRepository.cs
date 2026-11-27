using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.Notifications
{
    public interface IMovieNotificationStatusRepository :
        IProviderStatusRepository<MovieNotificationStatus>
    {
    }

    public class MovieNotificationStatusRepository :
        ProviderStatusRepository<MovieNotificationStatus>,
        IMovieNotificationStatusRepository
    {
        public MovieNotificationStatusRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
