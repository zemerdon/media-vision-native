using System.Collections.Generic;
using System.Threading.Tasks;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Download
{
    public interface IMovieDownloadClient : IDownloadClient
    {
        Task<string> Download(RemoteMovie remoteMovie, IIndexer indexer);
        IEnumerable<DownloadClientItem> GetMovieItems();
        DownloadClientItem GetMovieImportItem(DownloadClientItem item, DownloadClientItem previousImportAttempt);
        void MarkMovieItemAsImported(DownloadClientItem item);
    }
}
