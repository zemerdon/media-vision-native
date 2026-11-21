using System.Collections.Generic;
using MediaVision.Core.Movies.Statistics;
using MediaVision.Core.Qualities;

namespace MediaVision.Api.V3.Movies
{
    public class MovieStatisticsResource
    {
        public int MovieCount { get; set; }
        public int MonitoredMovieCount { get; set; }
        public int DownloadedMovieCount { get; set; }
        public int MissingMovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
        public List<MovieQualityProfileStatisticsResource> QualityProfileStatistics { get; set; } = new();
        public List<MovieQualityStatisticsResource> QualityStatistics { get; set; } = new();
        public List<MovieTagStatisticsResource> TagStatistics { get; set; } = new();
    }

    public class MovieQualityProfileStatisticsResource
    {
        public int QualityProfileId { get; set; }
        public string Name { get; set; }
        public int MovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public class MovieQualityStatisticsResource
    {
        public Quality Quality { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public class MovieTagStatisticsResource
    {
        public int TagId { get; set; }
        public string Label { get; set; }
        public int MovieCount { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public static class MovieStatisticsResourceMapper
    {
        public static MovieStatisticsResource ToResource(MovieLibraryStatistics statistics)
        {
            return new MovieStatisticsResource
            {
                MovieCount = statistics.MovieCount,
                MonitoredMovieCount = statistics.MonitoredMovieCount,
                DownloadedMovieCount = statistics.DownloadedMovieCount,
                MissingMovieCount = statistics.MissingMovieCount,
                MovieFileCount = statistics.MovieFileCount,
                SizeOnDisk = statistics.SizeOnDisk,
                QualityProfileStatistics = statistics.QualityProfileStatistics.ConvertAll(
                    item => new MovieQualityProfileStatisticsResource
                    {
                        QualityProfileId = item.QualityProfileId,
                        Name = item.Name,
                        MovieCount = item.MovieCount,
                        MovieFileCount = item.MovieFileCount,
                        SizeOnDisk = item.SizeOnDisk
                    }),
                QualityStatistics = statistics.QualityStatistics.ConvertAll(
                    item => new MovieQualityStatisticsResource
                    {
                        Quality = item.Quality,
                        MovieFileCount = item.MovieFileCount,
                        SizeOnDisk = item.SizeOnDisk
                    }),
                TagStatistics = statistics.TagStatistics.ConvertAll(
                    item => new MovieTagStatisticsResource
                    {
                        TagId = item.TagId,
                        Label = item.Label,
                        MovieCount = item.MovieCount,
                        MovieFileCount = item.MovieFileCount,
                        SizeOnDisk = item.SizeOnDisk
                    })
            };
        }
    }
}
