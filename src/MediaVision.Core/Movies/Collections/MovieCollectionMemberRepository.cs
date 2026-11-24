using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Collections;

public interface IMovieCollectionMemberRepository :
    IBasicRepository<MovieCollectionMember>
{
    List<MovieCollectionMember> AllForCollection(int collectionId);
}

public class MovieCollectionMemberRepository :
    BasicRepository<MovieCollectionMember>,
    IMovieCollectionMemberRepository
{
    public MovieCollectionMemberRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }

    public List<MovieCollectionMember> AllForCollection(int collectionId)
    {
        return Query(member => member.MovieCollectionId == collectionId)
            .ToList();
    }
}
