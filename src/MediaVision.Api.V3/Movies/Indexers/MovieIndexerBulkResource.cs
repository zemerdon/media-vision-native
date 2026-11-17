using System.Collections.Generic;
using MediaVision.Core.Movies.Indexers;

namespace MediaVision.Api.V3.Movies.Indexers
{
    public class MovieIndexerBulkResource : ProviderBulkResource<MovieIndexerBulkResource>
    {
        public bool? EnableRss { get; set; }
        public bool? EnableAutomaticSearch { get; set; }
        public bool? EnableInteractiveSearch { get; set; }
        public int? Priority { get; set; }
    }

    public class MovieIndexerBulkResourceMapper : ProviderBulkResourceMapper<MovieIndexerBulkResource, MovieIndexerDefinition>
    {
        public override List<MovieIndexerDefinition> UpdateModel(MovieIndexerBulkResource resource, List<MovieIndexerDefinition> existingDefinitions)
        {
            if (resource == null)
            {
                return new List<MovieIndexerDefinition>();
            }

            existingDefinitions.ForEach(existing =>
            {
                existing.EnableRss = resource.EnableRss ?? existing.EnableRss;
                existing.EnableAutomaticSearch = resource.EnableAutomaticSearch ?? existing.EnableAutomaticSearch;
                existing.EnableInteractiveSearch = resource.EnableInteractiveSearch ?? existing.EnableInteractiveSearch;
                existing.Priority = resource.Priority ?? existing.Priority;
            });

            return existingDefinitions;
        }
    }
}
