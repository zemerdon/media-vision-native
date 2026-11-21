using MediaVision.Common.Messaging;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.MediaFiles;

namespace MediaVision.Core.Download
{
    public class MovieDownloadCompletedEvent : IEvent
    {
        public MovieTrackedDownload TrackedDownload { get; }
        public int MovieId { get; }
        public MovieFile MovieFile { get; }
        public bool IsUpgrade { get; }
        public long? PreviousSize { get; }
        public string PreviousPath { get; }

        public MovieDownloadCompletedEvent(
            MovieTrackedDownload trackedDownload,
            int movieId,
            MovieFile movieFile,
            bool isUpgrade = false,
            long? previousSize = null,
            string previousPath = null)
        {
            TrackedDownload = trackedDownload;
            MovieId = movieId;
            MovieFile = movieFile;
            IsUpgrade = isUpgrade;
            PreviousSize = previousSize;
            PreviousPath = previousPath;
        }
    }
}
