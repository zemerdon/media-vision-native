using System;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Download.TrackedDownloads
{
    public class MovieTrackedDownload
    {
        public int DownloadClient { get; set; }
        public DownloadClientItem DownloadItem { get; set; }
        public DownloadClientItem ImportItem { get; set; }
        public TrackedDownloadState State { get; set; }
        public TrackedDownloadStatus Status { get; private set; }
        public RemoteMovie RemoteMovie { get; set; }
        public TrackedDownloadStatusMessage[] StatusMessages { get; private set; }
        public DownloadProtocol Protocol { get; set; }
        public string Indexer { get; set; }
        public DateTime? Added { get; set; }
        public bool IsTrackable { get; set; }

        public MovieTrackedDownload()
        {
            StatusMessages = Array.Empty<TrackedDownloadStatusMessage>();
        }

        public void Warn(string message, params object[] args)
        {
            Status = TrackedDownloadStatus.Warning;
            StatusMessages =
            [
                new TrackedDownloadStatusMessage(DownloadItem.Title, string.Format(message, args))
            ];
        }
    }
}
