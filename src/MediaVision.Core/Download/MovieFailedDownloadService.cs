using System;
using System.Linq;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download.History;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Download
{
    public interface IMovieFailedDownloadService
    {
        void MarkAsFailed(int historyId, string message = null, string source = null, bool skipRedownload = false);
        void MarkAsFailed(MovieTrackedDownload trackedDownload, string message = null, string source = null, bool skipRedownload = false);
        void Check(MovieTrackedDownload trackedDownload);
        void ProcessFailed(MovieTrackedDownload trackedDownload);
    }

    public class MovieFailedDownloadService : IMovieFailedDownloadService
    {
        private readonly IDownloadHistoryRepository _historyRepository;
        private readonly IMovieTrackedDownloadService _movieTrackedDownloadService;
        private readonly IEventAggregator _eventAggregator;

        public MovieFailedDownloadService(
            IDownloadHistoryRepository historyRepository,
            IMovieTrackedDownloadService movieTrackedDownloadService,
            IEventAggregator eventAggregator)
        {
            _historyRepository = historyRepository;
            _movieTrackedDownloadService = movieTrackedDownloadService;
            _eventAggregator = eventAggregator;
        }

        public void MarkAsFailed(int historyId, string message = null, string source = null, bool skipRedownload = false)
        {
            var history = _historyRepository.Get(historyId);

            if (history.MovieId <= 0)
            {
                throw new InvalidOperationException("Unable to mark Movie download as failed, history item does not belong to a Movie");
            }

            var grabbed = history.EventType == DownloadHistoryEventType.DownloadGrabbed
                ? history
                : GetGrabbedHistory(history.DownloadId, history.DownloadClientId);

            if (grabbed == null)
            {
                throw new InvalidOperationException("Unable to mark Movie download as failed, no Movie grabbed history available");
            }

            PublishDownloadFailedEvent(
                grabbed,
                message ?? "Manually marked as failed",
                source,
                _movieTrackedDownloadService.Find(grabbed.DownloadClientId, grabbed.DownloadId),
                skipRedownload);
        }

        public void MarkAsFailed(
            MovieTrackedDownload trackedDownload,
            string message = null,
            string source = null,
            bool skipRedownload = false)
        {
            var history = GetGrabbedHistory(trackedDownload.DownloadItem.DownloadId, trackedDownload.DownloadClient);

            if (history == null)
            {
                throw new InvalidOperationException("Unable to mark Movie download as failed, no Movie grabbed history available");
            }

            PublishDownloadFailedEvent(
                history,
                message ?? "Manually marked as failed",
                source,
                trackedDownload,
                skipRedownload);
        }

        public void Check(MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload.State != TrackedDownloadState.Downloading &&
                trackedDownload.State != TrackedDownloadState.ImportBlocked)
            {
                return;
            }

            if (!trackedDownload.DownloadItem.IsEncrypted &&
                trackedDownload.DownloadItem.Status != DownloadItemStatus.Failed)
            {
                return;
            }

            if (GetGrabbedHistory(trackedDownload.DownloadItem.DownloadId, trackedDownload.DownloadClient) == null)
            {
                trackedDownload.Warn(
                    trackedDownload.DownloadItem.IsEncrypted
                        ? "Movie download is encrypted and wasn't grabbed by Media Vision, skipping automatic download handling"
                        : "Movie download has failed and wasn't grabbed by Media Vision, skipping automatic download handling");
                return;
            }

            trackedDownload.State = TrackedDownloadState.FailedPending;
        }

        public void ProcessFailed(MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload.State != TrackedDownloadState.FailedPending)
            {
                return;
            }

            var history = GetGrabbedHistory(trackedDownload.DownloadItem.DownloadId, trackedDownload.DownloadClient);

            if (history == null)
            {
                return;
            }

            var failure = "Failed Movie download detected";

            if (trackedDownload.DownloadItem.IsEncrypted)
            {
                failure = "Encrypted Movie download detected";
            }
            else if (trackedDownload.DownloadItem.Status == DownloadItemStatus.Failed &&
                     trackedDownload.DownloadItem.Message.IsNotNullOrWhiteSpace())
            {
                failure = trackedDownload.DownloadItem.Message;
            }

            trackedDownload.State = TrackedDownloadState.Failed;

            PublishDownloadFailedEvent(
                history,
                failure,
                $"{BuildInfo.AppName} Movie Failed Download Handling",
                trackedDownload);
        }

        private DownloadHistory GetGrabbedHistory(string downloadId, int downloadClientId)
        {
            if (downloadId.IsNullOrWhiteSpace())
            {
                return null;
            }

            return _historyRepository.FindByMovieDownloadId(downloadId, downloadClientId)
                .FirstOrDefault(history => history.EventType == DownloadHistoryEventType.DownloadGrabbed);
        }

        private static string GetData(
            System.Collections.Generic.Dictionary<string, string> data,
            string key,
            string defaultValue = null)
        {
            if (data == null)
            {
                return defaultValue;
            }

            if (data.TryGetValue(key, out var value))
            {
                return value;
            }

            var entry = data.FirstOrDefault(item =>
                item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

            return entry.Key == null ? defaultValue : entry.Value;
        }

        private void PublishDownloadFailedEvent(
            DownloadHistory history,
            string message,
            string source,
            MovieTrackedDownload trackedDownload = null,
            bool skipRedownload = false)
        {
            Enum.TryParse(
                GetData(history.Data, "ReleaseSource", ReleaseSourceType.Unknown.ToString()),
                out ReleaseSourceType releaseSource);

            var failedEvent = new MovieDownloadFailedEvent
            {
                MovieId = history.MovieId,
                Quality = trackedDownload?.RemoteMovie?.ParsedMovieInfo?.Quality,
                SourceTitle = history.SourceTitle,
                DownloadClient = GetData(history.Data, "DownloadClient"),
                DownloadId = history.DownloadId,
                Protocol = trackedDownload?.Protocol ?? history.Protocol,
                DownloadClientId = trackedDownload?.DownloadClient ?? history.DownloadClientId,
                Message = message,
                Source = source,
                Data = history.Data,
                TrackedDownload = trackedDownload,
                SkipRedownload = skipRedownload,
                ReleaseSource = releaseSource,
                Release = history.Release ?? trackedDownload?.RemoteMovie?.Release
            };

            _eventAggregator.PublishEvent(failedEvent);
        }
    }
}
