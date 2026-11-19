using MediaVision.Core.Qualities;

namespace MediaVision.Core.Profiles.Qualities;

public class QualityProfileSizeLimit
{
    public Quality Quality { get; set; }
    public double? MinSize { get; set; }
    public double? MaxSize { get; set; }
    public double? PreferredSize { get; set; }

    public QualityProfileSizeLimit(QualityDefinition qualityDefinition)
        : this(
            qualityDefinition.Quality,
            qualityDefinition.MinSize,
            qualityDefinition.MaxSize,
            qualityDefinition.PreferredSize)
    {
    }

    public QualityProfileSizeLimit(
        Quality quality,
        double? minSize,
        double? maxSize,
        double? preferredSize)
    {
        Quality = quality;
        MinSize = minSize;
        MaxSize = maxSize;
        PreferredSize = preferredSize;
    }
}
