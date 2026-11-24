using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Collections;

public interface IMovieCollectionRepository :
    IBasicRepository<MovieCollection>
{
    MovieCollection FindByTmdbId(int tmdbId);
    MovieCollection FindByCleanTitle(string cleanTitle);
}

public class MovieCollectionRepository :
    BasicRepository<MovieCollection>,
    IMovieCollectionRepository
{
    public MovieCollectionRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }

    public MovieCollection FindByTmdbId(int tmdbId)
    {
        return Query(collection => collection.TmdbId == tmdbId)
            .FirstOrDefault();
    }

    public MovieCollection FindByCleanTitle(string cleanTitle)
    {
        return Query(collection => collection.CleanTitle == cleanTitle)
            .FirstOrDefault();
    }
}
