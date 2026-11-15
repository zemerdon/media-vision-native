using System.Collections.Generic;
using MediaVision.Common.Messaging;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Download
{
    public class MovieDownloadFailedEvent : IEvent
    {
        public MovieDownloadFailedEvent()
        {
            Data = new Dictionary<string, string>();
        }

        public int MovieId { get; set; }
        public QualityModel Quality { get; set; }
        public string SourceTitle { get; set; }
        public string DownloadClient { get; set; }
        public string DownloadId { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public int DownloadClientId { get; set; }
        public string Message { get; set; }
        public string Source { get; set; }
        public Dictionary<string, string> Data { get; set; }
        public MovieTrackedDownload TrackedDownload { get; set; }
        public bool SkipRedownload { get; set; }
        public ReleaseSourceType ReleaseSource { get; set; }
        public ReleaseInfo Release { get; set; }
    }
}
