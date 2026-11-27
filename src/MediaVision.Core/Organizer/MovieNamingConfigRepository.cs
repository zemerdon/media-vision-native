using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Organizer
{
    public interface IMovieNamingConfigRepository : IBasicRepository<MovieNamingConfig>
    {
    }

    public class MovieNamingConfigRepository : BasicRepository<MovieNamingConfig>, IMovieNamingConfigRepository
    {
        public MovieNamingConfigRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
