using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Indexers;

namespace MediaVision.Api.V3.Movies.Indexers
{
    public class MovieIndexerResource : ProviderResource<MovieIndexerResource>
    {
        public bool EnableRss { get; set; }
        public bool EnableAutomaticSearch { get; set; }
        public bool EnableInteractiveSearch { get; set; }
        public bool SupportsRss { get; set; }
        public bool SupportsSearch { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public int Priority { get; set; }
        public int DownloadClientId { get; set; }
    }

    public class MovieIndexerResourceMapper : ProviderResourceMapper<MovieIndexerResource, MovieIndexerDefinition>
    {
        public override MovieIndexerResource ToResource(MovieIndexerDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var resource = base.ToResource(definition);
            resource.EnableRss = definition.EnableRss;
            resource.EnableAutomaticSearch = definition.EnableAutomaticSearch;
            resource.EnableInteractiveSearch = definition.EnableInteractiveSearch;
            resource.SupportsRss = definition.SupportsRss;
            resource.SupportsSearch = definition.SupportsSearch;
            resource.Protocol = definition.Protocol;
            resource.Priority = definition.Priority;
            resource.DownloadClientId = definition.DownloadClientId;
            return resource;
        }

        public override MovieIndexerDefinition ToModel(MovieIndexerResource resource, MovieIndexerDefinition existingDefinition)
        {
            if (resource == null)
            {
                return null;
            }

            var definition = base.ToModel(resource, existingDefinition);
            definition.EnableRss = resource.EnableRss;
            definition.EnableAutomaticSearch = resource.EnableAutomaticSearch;
            definition.EnableInteractiveSearch = resource.EnableInteractiveSearch;
            definition.Priority = resource.Priority;
            definition.DownloadClientId = resource.DownloadClientId;
            return definition;
        }
    }
}
