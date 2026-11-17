using MediaVision.Common.Messaging;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Download
{
    public class MovieGrabbedEvent : IEvent
    {
        public RemoteMovie Movie { get; }
        public int DownloadClientId { get; set; }
        public string DownloadClient { get; set; }
        public string DownloadClientName { get; set; }
        public string DownloadId { get; set; }

        public MovieGrabbedEvent(RemoteMovie movie)
        {
            Movie = movie;
        }
    }
}
