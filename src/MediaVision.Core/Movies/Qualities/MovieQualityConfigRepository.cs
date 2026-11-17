using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieQualityConfigRepository : IBasicRepository<MovieQualityConfig>
    {
    }

    public class MovieQualityConfigRepository : BasicRepository<MovieQualityConfig>, IMovieQualityConfigRepository
    {
        public MovieQualityConfigRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
