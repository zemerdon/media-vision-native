using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadConfigRepository : IBasicRepository<MovieDownloadConfig>
    {
    }

    public class MovieDownloadConfigRepository : BasicRepository<MovieDownloadConfig>, IMovieDownloadConfigRepository
    {
        public MovieDownloadConfigRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
