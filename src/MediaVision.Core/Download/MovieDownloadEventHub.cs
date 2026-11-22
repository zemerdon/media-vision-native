using System;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.DownloadClients;
using NLog;

namespace MediaVision.Core.Download
{
    public class MovieDownloadEventHub :
        IHandle<MovieDownloadFailedEvent>,
        IHandle<MovieDownloadCompletedEvent>,
        IHandle<MovieDownloadCanBeRemovedEvent>
    {
        private readonly IMovieProvideDownloadClient _downloadClientProvider;
        private readonly IMovieTrackedDownloadService _movieTrackedDownloadService;
        private readonly Logger _logger;

        public MovieDownloadEventHub(
            IMovieProvideDownloadClient downloadClientProvider,
            IMovieTrackedDownloadService movieTrackedDownloadService,
            Logger logger)
        {
            _downloadClientProvider = downloadClientProvider;
            _movieTrackedDownloadService = movieTrackedDownloadService;
            _logger = logger;
        }

        public void Handle(MovieDownloadFailedEvent message)
        {
            var trackedDownload = message.TrackedDownload;

            if (trackedDownload == null || !trackedDownload.DownloadItem.CanBeRemoved)
            {
                return;
            }

            var downloadClient = _downloadClientProvider.Get(trackedDownload.DownloadClient);
            var definition = (MovieDownloadClientDefinition)downloadClient.Definition;

            if (!definition.RemoveFailedDownloads)
            {
                return;
            }

            RemoveFromDownloadClient(trackedDownload, downloadClient);
        }

        public void Handle(MovieDownloadCompletedEvent message)
        {
            var trackedDownload = message.TrackedDownload;

            if (trackedDownload == null || trackedDownload.DownloadClient <= 0)
            {
                return;
            }

            var downloadClient = _downloadClientProvider.Get(trackedDownload.DownloadClient);
            var definition = (MovieDownloadClientDefinition)downloadClient.Definition;

            MarkItemAsImported(trackedDownload, downloadClient);

            if (!trackedDownload.DownloadItem.CanBeRemoved ||
                trackedDownload.DownloadItem.Status == DownloadItemStatus.Downloading ||
                !definition.RemoveCompletedDownloads)
            {
                return;
            }

            RemoveFromDownloadClient(trackedDownload, downloadClient);
        }

        public void Handle(MovieDownloadCanBeRemovedEvent message)
        {
            var trackedDownload = message.TrackedDownload;
            var downloadClient = _downloadClientProvider.Get(trackedDownload.DownloadClient);
            var definition = (MovieDownloadClientDefinition)downloadClient.Definition;

            if (!trackedDownload.DownloadItem.CanBeRemoved || !definition.RemoveCompletedDownloads)
            {
                return;
            }

            RemoveFromDownloadClient(trackedDownload, downloadClient);
        }

        private void RemoveFromDownloadClient(MovieTrackedDownload trackedDownload, IMovieDownloadClient downloadClient)
        {
            try
            {
                _logger.Debug(
                    "[{0}] Removing Movie download from {1} history",
                    trackedDownload.DownloadItem.Title,
                    trackedDownload.DownloadItem.DownloadClientInfo.Name);

                downloadClient.RemoveItem(trackedDownload.DownloadItem, true);
                _movieTrackedDownloadService.StopTracking(trackedDownload.DownloadClient, trackedDownload.DownloadItem.DownloadId);
            }
            catch (NotSupportedException)
            {
                _logger.Warn(
                    "Removing Movie item not supported by your download client ({0}).",
                    downloadClient.Definition.Name);
            }
            catch (Exception ex)
            {
                _logger.Error(
                    ex,
                    "Couldn't remove Movie item {0} from client {1}",
                    trackedDownload.DownloadItem.Title,
                    downloadClient.Name);
            }
        }

        private void MarkItemAsImported(MovieTrackedDownload trackedDownload, IMovieDownloadClient downloadClient)
        {
            try
            {
                downloadClient.MarkMovieItemAsImported(trackedDownload.DownloadItem);
            }
            catch (NotSupportedException ex)
            {
                _logger.Debug(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.Error(
                    ex,
                    "Couldn't mark Movie item {0} as imported from client {1}",
                    trackedDownload.DownloadItem.Title,
                    downloadClient.Name);
            }
        }
    }
}
