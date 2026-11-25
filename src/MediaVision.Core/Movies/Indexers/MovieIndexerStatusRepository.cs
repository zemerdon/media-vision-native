using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieIndexerStatusRepository : IProviderStatusRepository<MovieIndexerStatus>
    {
    }

    public class MovieIndexerStatusRepository : ProviderStatusRepository<MovieIndexerStatus>, IMovieIndexerStatusRepository
    {
        public MovieIndexerStatusRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
