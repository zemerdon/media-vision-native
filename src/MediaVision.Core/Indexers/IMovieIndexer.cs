using System.Collections.Generic;
using System.Threading.Tasks;
using MediaVision.Core.IndexerSearch.Definitions;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Indexers
{
    public interface IMovieIndexer : IIndexer
    {
        Task<IList<ReleaseInfo>> Fetch(MovieSearchCriteria searchCriteria);
    }

    public interface IMovieIndexerRequestGenerator
    {
        IndexerPageableRequestChain GetSearchRequests(MovieSearchCriteria searchCriteria);
    }
}
