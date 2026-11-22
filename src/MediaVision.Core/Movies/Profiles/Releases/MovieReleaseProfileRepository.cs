using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Profiles.Releases;

public interface IMovieReleaseProfileRepository : IBasicRepository<MovieReleaseProfile>
{
}

public class MovieReleaseProfileRepository :
    BasicRepository<MovieReleaseProfile>,
    IMovieReleaseProfileRepository
{
    public MovieReleaseProfileRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
