using System;
using System.Collections.Generic;
using MediaVision.Api.V3.EpisodeFiles;
using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieFileResource : RestResource
    {
        public int MovieId { get; set; }
        public string RelativePath { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public DateTime DateAdded { get; set; }
        public string OriginalFilePath { get; set; }
        public string SourceTitle { get; set; }
        public string DownloadId { get; set; }
        public string ReleaseGroup { get; set; }
        public QualityModel Quality { get; set; }
        public string Edition { get; set; }
        public MediaInfoResource MediaInfo { get; set; }
        public List<int> CustomFormatIds { get; set; }
    }
}
