using System.Collections.Generic;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Indexers
{
    public interface IParseIndexerResponse
    {
        IList<ReleaseInfo> ParseResponse(IndexerResponse indexerResponse);
    }
}
