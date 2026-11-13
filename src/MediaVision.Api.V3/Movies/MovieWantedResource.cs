using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieWantedResource : RestResource
    {
        public string Title { get; set; }
        public string SortTitle { get; set; }
        public int Year { get; set; }
        public bool Monitored { get; set; }
        public int QualityProfileId { get; set; }
        public int MovieFileId { get; set; }
        public QualityModel Quality { get; set; }
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public int CustomFormatScore { get; set; }
        public bool QualityCutoffNotMet { get; set; }
    }
}
