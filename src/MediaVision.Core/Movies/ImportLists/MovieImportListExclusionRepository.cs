using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.ImportLists;

public interface IMovieImportListExclusionRepository :
    IBasicRepository<MovieImportListExclusion>
{
    MovieImportListExclusion FindByImdbId(string imdbId);
}

public class MovieImportListExclusionRepository :
    BasicRepository<MovieImportListExclusion>,
    IMovieImportListExclusionRepository
{
    public MovieImportListExclusionRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }

    public MovieImportListExclusion FindByImdbId(string imdbId)
    {
        return Query(item => item.ImdbId == imdbId).SingleOrDefault();
    }
}
