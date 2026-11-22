using MediaVision.Api.V5.Provider;
using MediaVision.Core.Extras.Metadata;

namespace MediaVision.Api.V5.Metadata;

public class MetadataBulkResource : ProviderBulkResource<MetadataBulkResource>
{
}

public class MetadataBulkResourceMapper : ProviderBulkResourceMapper<MetadataBulkResource, MetadataDefinition>
{
}
