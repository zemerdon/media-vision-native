using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Notifications
{
    public interface IMovieNotificationRepository :
        IProviderRepository<MovieNotificationDefinition>
    {
    }

    public class MovieNotificationRepository :
        ProviderRepository<MovieNotificationDefinition>,
        IMovieNotificationRepository
    {
        public MovieNotificationRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
