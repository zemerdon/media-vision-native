using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListStatusRepository :
        IProviderStatusRepository<MovieImportListStatus>
    {
    }

    public class MovieImportListStatusRepository :
        ProviderStatusRepository<MovieImportListStatus>,
        IMovieImportListStatusRepository
    {
        public MovieImportListStatusRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
