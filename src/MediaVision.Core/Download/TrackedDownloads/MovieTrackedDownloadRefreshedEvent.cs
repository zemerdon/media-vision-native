using System.Collections.Generic;
using MediaVision.Common.Messaging;

namespace MediaVision.Core.Download.TrackedDownloads
{
    public class MovieTrackedDownloadRefreshedEvent : IEvent
    {
        public List<MovieTrackedDownload> TrackedDownloads { get; }

        public MovieTrackedDownloadRefreshedEvent(List<MovieTrackedDownload> trackedDownloads)
        {
            TrackedDownloads = trackedDownloads;
        }
    }
}
