using System.Collections.Generic;
using MediaVision.Core.Movies.DownloadClients;

namespace MediaVision.Api.V3.Movies.DownloadClients
{
    public class MovieDownloadClientBulkResource : ProviderBulkResource<MovieDownloadClientBulkResource>
    {
        public bool? Enable { get; set; }
        public int? Priority { get; set; }
        public bool? RemoveCompletedDownloads { get; set; }
        public bool? RemoveFailedDownloads { get; set; }
    }

    public class MovieDownloadClientBulkResourceMapper : ProviderBulkResourceMapper<MovieDownloadClientBulkResource, MovieDownloadClientDefinition>
    {
        public override List<MovieDownloadClientDefinition> UpdateModel(
            MovieDownloadClientBulkResource resource,
            List<MovieDownloadClientDefinition> existingDefinitions)
        {
            if (resource == null)
            {
                return new List<MovieDownloadClientDefinition>();
            }

            existingDefinitions.ForEach(existing =>
            {
                existing.Enable = resource.Enable ?? existing.Enable;
                existing.Priority = resource.Priority ?? existing.Priority;
                existing.RemoveCompletedDownloads = resource.RemoveCompletedDownloads ?? existing.RemoveCompletedDownloads;
                existing.RemoveFailedDownloads = resource.RemoveFailedDownloads ?? existing.RemoveFailedDownloads;
            });

            return existingDefinitions;
        }
    }
}
