using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListItemRepository :
        IBasicRepository<MovieImportListItem>
    {
        List<MovieImportListItem> GetAllForList(int listId);
    }

    public class MovieImportListItemRepository :
        BasicRepository<MovieImportListItem>,
        IMovieImportListItemRepository
    {
        public MovieImportListItemRepository(
            IMainDatabase database,
            IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<MovieImportListItem> GetAllForList(int listId)
        {
            return Query(item => item.MovieImportListId == listId);
        }
    }
}
