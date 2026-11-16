using System;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListStatus : ProviderStatusBase
    {
        public DateTime? LastInfoSync { get; set; }
        public bool HasRemovedItemSinceLastSync { get; set; }
    }
}
