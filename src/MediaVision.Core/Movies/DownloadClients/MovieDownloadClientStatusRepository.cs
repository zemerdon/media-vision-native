using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadClientStatusRepository : IProviderStatusRepository<MovieDownloadClientStatus>
    {
    }

    public class MovieDownloadClientStatusRepository : ProviderStatusRepository<MovieDownloadClientStatus>, IMovieDownloadClientStatusRepository
    {
        public MovieDownloadClientStatusRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
