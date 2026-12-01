using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.Profiles.Releases;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Profiles.Releases;

public class MovieReleaseProfileResource : RestResource
{
    public string Name { get; set; }
    public bool Enabled { get; set; }
    public List<string> Required { get; set; }
    public List<string> Ignored { get; set; }
    public int IndexerId { get; set; }
    public HashSet<int> Tags { get; set; }
}

public static class MovieReleaseProfileResourceMapper
{
    public static MovieReleaseProfileResource ToResource(
        this MovieReleaseProfile model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieReleaseProfileResource
        {
            Id = model.Id,
            Name = model.Name,
            Enabled = model.Enabled,
            Required = model.Required ?? new List<string>(),
            Ignored = model.Ignored ?? new List<string>(),
            IndexerId = model.IndexerId,
            Tags = new HashSet<int>(model.Tags ?? new HashSet<int>())
        };
    }

    public static MovieReleaseProfile ToModel(
        this MovieReleaseProfileResource resource)
    {
        if (resource == null)
        {
            return null;
        }

        return new MovieReleaseProfile
        {
            Id = resource.Id,
            Name = resource.Name,
            Enabled = resource.Enabled,
            Required = resource.Required ?? new List<string>(),
            Ignored = resource.Ignored ?? new List<string>(),
            IndexerId = resource.IndexerId,
            Tags = new HashSet<int>(resource.Tags ?? new HashSet<int>())
        };
    }

    public static List<MovieReleaseProfileResource> ToResource(
        this IEnumerable<MovieReleaseProfile> models)
    {
        return models.Select(ToResource).ToList();
    }
}
