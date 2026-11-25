using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.AutoTagging;

public interface IMovieAutoTaggingRepository : IBasicRepository<MovieAutoTag>
{
}

public class MovieAutoTaggingRepository :
    BasicRepository<MovieAutoTag>,
    IMovieAutoTaggingRepository
{
    public MovieAutoTaggingRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
