using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Qualities;

public class QualityDefinitionResource : RestResource
{
    public Quality? Quality { get; set; }
    public string? Title { get; set; }
    public int Weight { get; set; }
    public double? MinSize { get; set; }
    public double? PreferredSize { get; set; }
    public double? MaxSize { get; set; }
}

public static class QualityDefinitionResourceMapper
{
    public static QualityDefinitionResource ToResource(this QualityDefinition model)
    {
        return new QualityDefinitionResource
        {
            Id = model.Id,
            Quality = model.Quality,
            Title = model.Title,
            Weight = model.Weight,
            MinSize = model.MinSize,
            PreferredSize = model.PreferredSize,
            MaxSize = model.MaxSize,
        };
    }

    public static QualityDefinition ToModel(this QualityDefinitionResource resource)
    {
        return new QualityDefinition
        {
            Id = resource.Id,
            Quality = resource.Quality,
            Title = resource.Title,
            Weight = resource.Weight,
            MinSize = resource.MinSize,
            PreferredSize = resource.PreferredSize,
            MaxSize = resource.MaxSize,
        };
    }

    public static List<QualityDefinitionResource> ToResource(this IEnumerable<QualityDefinition> models)
    {
        return models.Select(ToResource).ToList();
    }

    public static List<QualityDefinition> ToModel(this IEnumerable<QualityDefinitionResource> resources)
    {
        return resources.Select(ToModel).ToList();
    }
}
