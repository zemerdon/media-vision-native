using MediaVision.Core.Qualities;

namespace MediaVision.Core.Statistics;

public class QualityStatistics
{
    public Quality Quality { get; set; }
    public int EpisodeFileCount { get; set; }
    public long SizeOnDisk { get; set; }
}
