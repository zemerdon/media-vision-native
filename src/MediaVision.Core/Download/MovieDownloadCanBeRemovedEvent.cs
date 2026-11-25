using MediaVision.Common.Messaging;
using MediaVision.Core.Download.TrackedDownloads;

namespace MediaVision.Core.Download
{
    public class MovieDownloadCanBeRemovedEvent : IEvent
    {
        public MovieTrackedDownload TrackedDownload { get; }

        public MovieDownloadCanBeRemovedEvent(MovieTrackedDownload trackedDownload)
        {
            TrackedDownload = trackedDownload;
        }
    }
}
