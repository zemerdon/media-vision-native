using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListRepository :
        IProviderRepository<MovieImportListDefinition>
    {
    }

    public class MovieImportListRepository :
        ProviderRepository<MovieImportListDefinition>,
        IMovieImportListRepository
    {
        public MovieImportListRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
