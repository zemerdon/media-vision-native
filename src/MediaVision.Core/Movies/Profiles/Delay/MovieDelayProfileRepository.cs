using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Profiles.Delay;

public interface IMovieDelayProfileRepository :
    IBasicRepository<MovieDelayProfile>
{
}

public class MovieDelayProfileRepository :
    BasicRepository<MovieDelayProfile>,
    IMovieDelayProfileRepository
{
    public MovieDelayProfileRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
