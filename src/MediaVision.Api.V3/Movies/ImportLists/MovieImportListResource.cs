using System;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.ImportLists;

namespace MediaVision.Api.V3.Movies.ImportLists
{
    public class MovieImportListResource :
        ProviderResource<MovieImportListResource>
    {
        public bool Enabled { get; set; }
        public bool EnableAutomaticAdd { get; set; }
        public bool SearchOnAdd { get; set; }
        public bool Monitored { get; set; }
        public MovieStatusType MinimumAvailability { get; set; }
        public int QualityProfileId { get; set; }
        public int RootFolderId { get; set; }
        public ImportListType ListType { get; set; }
        public TimeSpan MinRefreshInterval { get; set; }
    }

    public class MovieImportListResourceMapper :
        ProviderResourceMapper<
            MovieImportListResource,
            MovieImportListDefinition>
    {
        public override MovieImportListResource ToResource(
            MovieImportListDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var resource = base.ToResource(definition);
            resource.Enabled = definition.Enabled;
            resource.EnableAutomaticAdd = definition.EnableAutomaticAdd;
            resource.SearchOnAdd = definition.SearchOnAdd;
            resource.Monitored = definition.Monitored;
            resource.MinimumAvailability = definition.MinimumAvailability;
            resource.QualityProfileId = definition.QualityProfileId;
            resource.RootFolderId = definition.RootFolderId;
            resource.ListType = definition.ListType;
            resource.MinRefreshInterval = definition.MinRefreshInterval;

            return resource;
        }

        public override MovieImportListDefinition ToModel(
            MovieImportListResource resource,
            MovieImportListDefinition existingDefinition)
        {
            if (resource == null)
            {
                return null;
            }

            var definition = base.ToModel(resource, existingDefinition);
            definition.Enabled = resource.Enabled;
            definition.EnableAutomaticAdd = resource.EnableAutomaticAdd;
            definition.SearchOnAdd = resource.SearchOnAdd;
            definition.Monitored = resource.Monitored;
            definition.MinimumAvailability = resource.MinimumAvailability;
            definition.QualityProfileId = resource.QualityProfileId;
            definition.RootFolderId = resource.RootFolderId;

            return definition;
        }
    }
}
