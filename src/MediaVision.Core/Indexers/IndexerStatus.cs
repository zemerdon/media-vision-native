using MediaVision.Core.Parser.Model;
using MediaVision.Core.ThingiProvider.Status;

namespace MediaVision.Core.Indexers
{
    public class IndexerStatus : ProviderStatusBase
    {
        public ReleaseInfo LastRssSyncReleaseInfo { get; set; }
    }
}
