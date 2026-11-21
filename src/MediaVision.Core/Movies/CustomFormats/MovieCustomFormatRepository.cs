using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.CustomFormats
{
    public interface IMovieCustomFormatRepository : IBasicRepository<MovieCustomFormat>
    {
    }

    public class MovieCustomFormatRepository : BasicRepository<MovieCustomFormat>, IMovieCustomFormatRepository
    {
        public MovieCustomFormatRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
