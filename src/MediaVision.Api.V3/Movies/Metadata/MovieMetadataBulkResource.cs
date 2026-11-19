using MediaVision.Core.Movies.Metadata;

namespace MediaVision.Api.V3.Movies.Metadata
{
    public class MovieMetadataBulkResource :
        ProviderBulkResource<MovieMetadataBulkResource>
    {
    }

    public class MovieMetadataBulkResourceMapper :
        ProviderBulkResourceMapper<MovieMetadataBulkResource, MovieMetadataDefinition>
    {
    }
}
