using System.Collections.Generic;
using MediaVision.Common.Extensions;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Collections;

public class MovieCollectionRefreshCommand : Command
{
    public MovieCollectionRefreshCommand()
    {
        CollectionIds = new List<int>();
    }

    public MovieCollectionRefreshCommand(List<int> collectionIds)
    {
        CollectionIds = collectionIds ?? new List<int>();
    }

    public List<int> CollectionIds { get; set; }

    public override bool SendUpdatesToClient => true;
    public override bool UpdateScheduledTask => CollectionIds.Empty();
    public override bool IsLongRunning => true;
    public override string CompletionMessage => "Movie collections refreshed";
}
