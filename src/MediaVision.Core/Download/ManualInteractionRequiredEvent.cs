using MediaVision.Common.Messaging;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Download
{
    public class ManualInteractionRequiredEvent : IEvent
    {
        public RemoteEpisode Episode { get; private set; }
        public TrackedDownload TrackedDownload { get; private set; }
        public GrabbedReleaseInfo Release { get; private set; }

        public ManualInteractionRequiredEvent(TrackedDownload trackedDownload, GrabbedReleaseInfo release)
        {
            TrackedDownload = trackedDownload;
            Episode = trackedDownload.RemoteEpisode;
            Release = release;
        }
    }
}
