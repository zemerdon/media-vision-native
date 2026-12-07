using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.DownloadClients;

namespace MediaVision.Api.V3.Movies.DownloadClients
{
    public class MovieDownloadClientResource : ProviderResource<MovieDownloadClientResource>
    {
        public bool Enable { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public int Priority { get; set; }
        public bool RemoveCompletedDownloads { get; set; }
        public bool RemoveFailedDownloads { get; set; }
    }

    public class MovieDownloadClientResourceMapper : ProviderResourceMapper<MovieDownloadClientResource, MovieDownloadClientDefinition>
    {
        public override MovieDownloadClientResource ToResource(MovieDownloadClientDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var resource = base.ToResource(definition);
            resource.Enable = definition.Enable;
            resource.Protocol = definition.Protocol;
            resource.Priority = definition.Priority;
            resource.RemoveCompletedDownloads = definition.RemoveCompletedDownloads;
            resource.RemoveFailedDownloads = definition.RemoveFailedDownloads;
            return resource;
        }

        public override MovieDownloadClientDefinition ToModel(
            MovieDownloadClientResource resource,
            MovieDownloadClientDefinition existingDefinition)
        {
            if (resource == null)
            {
                return null;
            }

            var definition = base.ToModel(resource, existingDefinition);
            definition.Enable = resource.Enable;
            definition.Protocol = resource.Protocol;
            definition.Priority = resource.Priority;
            definition.RemoveCompletedDownloads = resource.RemoveCompletedDownloads;
            definition.RemoveFailedDownloads = resource.RemoveFailedDownloads;
            return definition;
        }
    }
}
