using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Metadata;

public interface IMovieMetadataConfigRepository :
    IBasicRepository<MovieMetadataConfig>
{
}

public class MovieMetadataConfigRepository :
    BasicRepository<MovieMetadataConfig>,
    IMovieMetadataConfigRepository
{
    public MovieMetadataConfigRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
