using System;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieBlocklistResource : RestResource
    {
        public int MovieId { get; set; }
        public string MovieTitle { get; set; }
        public int MovieYear { get; set; }
        public string DownloadId { get; set; }
        public string SourceTitle { get; set; }
        public QualityModel Quality { get; set; }
        public DateTime Date { get; set; }
        public DateTime? PublishedDate { get; set; }
        public long? Size { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public string Indexer { get; set; }
        public string Message { get; set; }
        public string Source { get; set; }
        public string TorrentInfoHash { get; set; }
        public ReleaseSourceType ReleaseSource { get; set; }
    }
}
