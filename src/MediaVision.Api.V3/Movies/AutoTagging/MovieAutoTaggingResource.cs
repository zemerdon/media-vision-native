using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using MediaVision.Core.Movies.AutoTagging;
using MediaVision.Core.Movies.AutoTagging.Specifications;
using MediaVision.Http.ClientSchema;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.AutoTagging;

public class MovieAutoTaggingResource : RestResource
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public override int Id { get; set; }

    public string Name { get; set; }
    public bool RemoveTagsAutomatically { get; set; }
    public HashSet<int> Tags { get; set; }
    public List<MovieAutoTaggingSpecificationSchema> Specifications { get; set; }
}

public static class MovieAutoTaggingResourceMapper
{
    public static MovieAutoTaggingResource ToResource(this MovieAutoTag model)
    {
        return new MovieAutoTaggingResource
        {
            Id = model.Id,
            Name = model.Name,
            RemoveTagsAutomatically = model.RemoveTagsAutomatically,
            Tags = model.Tags,
            Specifications = model.Specifications
                .Select(specification => specification.ToSchema())
                .ToList()
        };
    }

    public static List<MovieAutoTaggingResource> ToResource(
        this IEnumerable<MovieAutoTag> models)
    {
        return models.Select(ToResource).ToList();
    }

    public static MovieAutoTag ToModel(
        this MovieAutoTaggingResource resource,
        List<IMovieAutoTaggingSpecification> specifications)
    {
        return new MovieAutoTag
        {
            Id = resource.Id,
            Name = resource.Name,
            RemoveTagsAutomatically = resource.RemoveTagsAutomatically,
            Tags = resource.Tags ?? new HashSet<int>(),
            Specifications = resource.Specifications
                .Select(resourceSpecification =>
                    MapSpecification(
                        resourceSpecification,
                        specifications))
                .ToList()
        };
    }

    private static IMovieAutoTaggingSpecification MapSpecification(
        MovieAutoTaggingSpecificationSchema resource,
        List<IMovieAutoTaggingSpecification> specifications)
    {
        var matching = specifications.SingleOrDefault(
            specification =>
                specification.GetType().Name == resource.Implementation);

        if (matching == null)
        {
            throw new ArgumentException(
                $"{resource.Implementation} is not a valid Movie auto-tagging specification");
        }

        var specification =
            (IMovieAutoTaggingSpecification)SchemaBuilder.ReadFromSchema(
                resource.Fields,
                matching.GetType(),
                null);

        specification.Name = resource.Name;
        specification.Negate = resource.Negate;
        specification.Required = resource.Required;
        return specification;
    }
}
