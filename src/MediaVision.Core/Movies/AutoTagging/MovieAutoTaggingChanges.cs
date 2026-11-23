using System.Collections.Generic;

namespace MediaVision.Core.Movies.AutoTagging;

public class MovieAutoTaggingChanges
{
    public MovieAutoTaggingChanges()
    {
        TagsToAdd = new HashSet<int>();
        TagsToRemove = new HashSet<int>();
    }

    public HashSet<int> TagsToAdd { get; set; }
    public HashSet<int> TagsToRemove { get; set; }
}
