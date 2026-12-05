using MediaVision.Core.Datastore;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Qualities;

public class MovieQualityDefinition : ModelBase
{
    public Quality Quality { get; set; }
    public string Title { get; set; }
    public string GroupName { get; set; }
    public int Weight { get; set; }
    public double? MinSize { get; set; }
    public double? MaxSize { get; set; }
    public double? PreferredSize { get; set; }

    public MovieQualityDefinition()
    {
    }

    public MovieQualityDefinition(Quality quality)
    {
        Quality = quality;
        Title = quality.Name;
    }

    public override string ToString()
    {
        return Quality.Name;
    }
}
