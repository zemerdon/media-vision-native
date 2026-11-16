using MediaVision.Core.Movies.Metadata;

namespace MediaVision.Api.V3.Movies.Metadata
{
    public class MovieMetadataResource : ProviderResource<MovieMetadataResource>
    {
        public bool Enable { get; set; }
    }

    public class MovieMetadataResourceMapper :
        ProviderResourceMapper<MovieMetadataResource, MovieMetadataDefinition>
    {
        public override MovieMetadataResource ToResource(
            MovieMetadataDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var resource = base.ToResource(definition);
            resource.Enable = definition.Enable;

            return resource;
        }

        public override MovieMetadataDefinition ToModel(
            MovieMetadataResource resource,
            MovieMetadataDefinition existingDefinition)
        {
            if (resource == null)
            {
                return null;
            }

            var definition = base.ToModel(resource, existingDefinition);
            definition.Enable = resource.Enable;

            return definition;
        }
    }
}
