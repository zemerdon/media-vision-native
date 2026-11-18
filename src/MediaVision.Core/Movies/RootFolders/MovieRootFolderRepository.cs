using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.RootFolders
{
    public interface IMovieRootFolderRepository : IBasicRepository<MovieRootFolder>
    {
    }

    public class MovieRootFolderRepository : BasicRepository<MovieRootFolder>, IMovieRootFolderRepository
    {
        public MovieRootFolderRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        protected override bool PublishModelEvents => true;
    }
}
