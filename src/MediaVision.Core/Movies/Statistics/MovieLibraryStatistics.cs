using System.Collections.Generic;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Statistics
{
    public class MovieLibraryStatistics
    {
        public int MovieCount { get; set; }
        public int MonitoredMovieCount { get; set; }
        public int DownloadedMovieCount { get; set; }
        public int MissingMovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
        public List<MovieQualityProfileStatistics> QualityProfileStatistics { get; set; } = new();
        public List<MovieQualityStatistics> QualityStatistics { get; set; } = new();
        public List<MovieTagStatistics> TagStatistics { get; set; } = new();
    }

    public class MovieQualityProfileStatistics
    {
        public int QualityProfileId { get; set; }
        public string Name { get; set; }
        public int MovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public class MovieQualityStatistics
    {
        public Quality Quality { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public class MovieTagStatistics
    {
        public int TagId { get; set; }
        public string Label { get; set; }
        public int MovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }
}
