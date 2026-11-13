using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Movies.AutoTagging.Specifications;

namespace MediaVision.Core.Movies.AutoTagging;

public class MovieAutoTag : ModelBase
{
    public MovieAutoTag()
    {
        Tags = new HashSet<int>();
        Specifications = new List<IMovieAutoTaggingSpecification>();
    }

    public string Name { get; set; }
    public List<IMovieAutoTaggingSpecification> Specifications { get; set; }
    public bool RemoveTagsAutomatically { get; set; }
    public HashSet<int> Tags { get; set; }
}
