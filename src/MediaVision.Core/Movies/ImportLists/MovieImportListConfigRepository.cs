using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.ImportLists;

public interface IMovieImportListConfigRepository :
    IBasicRepository<MovieImportListConfig>
{
}

public class MovieImportListConfigRepository :
    BasicRepository<MovieImportListConfig>,
    IMovieImportListConfigRepository
{
    public MovieImportListConfigRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
