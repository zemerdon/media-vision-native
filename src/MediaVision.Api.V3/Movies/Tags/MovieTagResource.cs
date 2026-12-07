using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.Tags;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Tags
{
    public class MovieTagResource : RestResource
    {
        public string Label { get; set; }
    }

    public static class MovieTagResourceMapper
    {
        public static MovieTagResource ToResource(this MovieTag model)
        {
            if (model == null)
            {
                return null;
            }

            return new MovieTagResource
            {
                Id = model.Id,
                Label = model.Label
            };
        }

        public static MovieTag ToModel(this MovieTagResource resource)
        {
            if (resource == null)
            {
                return null;
            }

            return new MovieTag
            {
                Id = resource.Id,
                Label = resource.Label
            };
        }

        public static List<MovieTagResource> ToResource(this IEnumerable<MovieTag> models)
        {
            return models.Select(ToResource).ToList();
        }
    }
}
