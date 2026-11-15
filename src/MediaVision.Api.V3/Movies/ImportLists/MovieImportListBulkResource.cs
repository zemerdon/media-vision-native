using System.Collections.Generic;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.ImportLists;

namespace MediaVision.Api.V3.Movies.ImportLists
{
    public class MovieImportListBulkResource :
        ProviderBulkResource<MovieImportListBulkResource>
    {
        public bool? Enabled { get; set; }
        public bool? EnableAutomaticAdd { get; set; }
        public bool? SearchOnAdd { get; set; }
        public bool? Monitored { get; set; }
        public MovieStatusType? MinimumAvailability { get; set; }
        public int? QualityProfileId { get; set; }
        public int? RootFolderId { get; set; }
    }

    public class MovieImportListBulkResourceMapper :
        ProviderBulkResourceMapper<
            MovieImportListBulkResource,
            MovieImportListDefinition>
    {
        public override List<MovieImportListDefinition> UpdateModel(
            MovieImportListBulkResource resource,
            List<MovieImportListDefinition> existingDefinitions)
        {
            if (resource == null)
            {
                return new List<MovieImportListDefinition>();
            }

            existingDefinitions.ForEach(existing =>
            {
                existing.Enabled =
                    resource.Enabled ??
                    existing.Enabled;
                existing.EnableAutomaticAdd =
                    resource.EnableAutomaticAdd ??
                    existing.EnableAutomaticAdd;
                existing.SearchOnAdd =
                    resource.SearchOnAdd ??
                    existing.SearchOnAdd;
                existing.Monitored =
                    resource.Monitored ??
                    existing.Monitored;
                existing.MinimumAvailability =
                    resource.MinimumAvailability ??
                    existing.MinimumAvailability;
                existing.QualityProfileId =
                    resource.QualityProfileId ??
                    existing.QualityProfileId;
                existing.RootFolderId =
                    resource.RootFolderId ??
                    existing.RootFolderId;
            });

            return existingDefinitions;
        }
    }
}
