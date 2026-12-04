using System.Collections.Generic;

namespace MediaVision.Core.Movies.Indexers
{
    // Only Movie-owned persisted indexer settings may express this policy.
    // The shared transport and all Series settings remain unchanged.
    public interface IMovieRequiredIndexerFlagsSettings
    {
        IEnumerable<int> RequiredFlags { get; set; }
    }
}
