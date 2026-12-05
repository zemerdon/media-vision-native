using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Indexers;

public interface IMovieIndexerConfigRepository : IBasicRepository<MovieIndexerConfig>
{
}

public class MovieIndexerConfigRepository : BasicRepository<MovieIndexerConfig>, IMovieIndexerConfigRepository
{
    public MovieIndexerConfigRepository(IMainDatabase database, IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
