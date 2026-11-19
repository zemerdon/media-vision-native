using MediaVision.Core.Movies.DownloadClients;

namespace MediaVision.Core.Movies.Indexers
{
    public static class MovieIndexerDownloadClientPolicy
    {
        // All three records are strictly Movie-owned; no Series fallback.
        public static bool IsCompatible(
            MovieIndexerDefinition indexer,
            MovieDownloadClientDefinition downloadClient)
        {
            return indexer != null &&
                   downloadClient != null &&
                   downloadClient.Enable &&
                   indexer.Protocol == downloadClient.Protocol;
        }
    }
}
