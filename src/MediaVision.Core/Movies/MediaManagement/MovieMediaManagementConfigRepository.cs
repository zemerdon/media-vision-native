using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.MediaManagement
{
    public interface IMovieMediaManagementConfigRepository : IBasicRepository<MovieMediaManagementConfig>
    {
    }

    public class MovieMediaManagementConfigRepository :
        BasicRepository<MovieMediaManagementConfig>,
        IMovieMediaManagementConfigRepository
    {
        public MovieMediaManagementConfigRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
