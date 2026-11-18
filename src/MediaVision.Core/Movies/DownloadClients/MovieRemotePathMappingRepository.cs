using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieRemotePathMappingRepository : IBasicRepository<MovieRemotePathMapping>
    {
    }

    public class MovieRemotePathMappingRepository :
        BasicRepository<MovieRemotePathMapping>,
        IMovieRemotePathMappingRepository
    {
        public MovieRemotePathMappingRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        protected override bool PublishModelEvents => true;
    }
}
