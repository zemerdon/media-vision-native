using MediaVision.Core.Parser.Model;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Movies.Indexers
{
    public class MovieIndexerStatus : ProviderStatusBase
    {
        public ReleaseInfo LastRssSyncReleaseInfo { get; set; }
    }
}
