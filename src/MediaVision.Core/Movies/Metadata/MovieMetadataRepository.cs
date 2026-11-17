using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Metadata
{
    public interface IMovieMetadataRepository :
        IProviderRepository<MovieMetadataDefinition>
    {
    }

    public class MovieMetadataRepository :
        ProviderRepository<MovieMetadataDefinition>,
        IMovieMetadataRepository
    {
        public MovieMetadataRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
