using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Tags
{
    public interface IMovieTagRepository : IBasicRepository<MovieTag>
    {
        MovieTag GetByLabel(string label);
        MovieTag FindByLabel(string label);
        List<MovieTag> GetTags(HashSet<int> tagIds);
    }

    public class MovieTagRepository : BasicRepository<MovieTag>, IMovieTagRepository
    {
        public MovieTagRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public MovieTag GetByLabel(string label)
        {
            var model = Query(tag => tag.Label == label).SingleOrDefault();

            if (model == null)
            {
                throw new InvalidOperationException("Didn't find Movie tag with label " + label);
            }

            return model;
        }

        public MovieTag FindByLabel(string label)
        {
            return Query(tag => tag.Label == label).SingleOrDefault();
        }

        public List<MovieTag> GetTags(HashSet<int> tagIds)
        {
            return Query(tag => tagIds.Contains(tag.Id));
        }
    }
}
