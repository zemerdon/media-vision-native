using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Download.Pending;

public interface IMoviePendingReleaseRepository : IBasicRepository<MoviePendingRelease>
{
    List<MoviePendingRelease> AllForMovie(int movieId);
    void DeleteForMovies(List<int> movieIds);
}

public class MoviePendingReleaseRepository :
    BasicRepository<MoviePendingRelease>,
    IMoviePendingReleaseRepository
{
    public MoviePendingReleaseRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }

    public List<MoviePendingRelease> AllForMovie(int movieId)
    {
        return Query(item => item.MovieId == movieId);
    }

    public void DeleteForMovies(List<int> movieIds)
    {
        Delete(item => movieIds.Contains(item.MovieId));
    }
}
