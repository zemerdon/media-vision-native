using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.AutoTagging.Specifications;

namespace MediaVision.Core.Movies.AutoTagging;

public class MovieSpecificationMatchesGroup
{
    public Dictionary<IMovieAutoTaggingSpecification, bool> Matches { get; set; }

    public bool DidMatch =>
        !(Matches.Any(match => match.Key.Required && !match.Value) ||
          Matches.All(match => !match.Value));
}
