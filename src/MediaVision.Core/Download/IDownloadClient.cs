using System.Collections.Generic;
using System.Threading.Tasks;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Download
{
    public interface IDownloadClient : IProvider
    {
        DownloadProtocol Protocol { get; }
        Task<string> Download(RemoteEpisode remoteEpisode, IIndexer indexer);
        IEnumerable<DownloadClientItem> GetItems();
        DownloadClientItem GetImportItem(DownloadClientItem item, DownloadClientItem previousImportAttempt);
        void RemoveItem(DownloadClientItem item, bool deleteData);
        DownloadClientInfo GetStatus();
        void MarkItemAsImported(DownloadClientItem downloadClientItem);
    }

    // Optional provider capability; the owning manager must first establish
    // that this download was imported using its own persisted history.
    public interface IPostImportCategoryReconciler
    {
        bool NeedsPostImportCategoryUpdate(DownloadClientItem item);
    }
}
