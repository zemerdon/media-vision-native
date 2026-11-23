using System.Collections.Generic;
using MediaVision.Core.Movies.Notifications;

namespace MediaVision.Api.V3.Movies.Notifications
{
    public class MovieNotificationBulkResource :
        ProviderBulkResource<MovieNotificationBulkResource>
    {
        public bool? OnGrab { get; set; }
        public bool? OnDownload { get; set; }
        public bool? OnUpgrade { get; set; }
        public bool? OnRename { get; set; }
        public bool? OnMovieAdded { get; set; }
        public bool? OnMovieDelete { get; set; }
        public bool? OnMovieFileDelete { get; set; }
        public bool? OnMovieFileDeleteForUpgrade { get; set; }
        public bool? OnHealthIssue { get; set; }
        public bool? IncludeHealthWarnings { get; set; }
        public bool? OnHealthRestored { get; set; }
        public bool? OnApplicationUpdate { get; set; }
    }

    public class MovieNotificationBulkResourceMapper :
        ProviderBulkResourceMapper<
            MovieNotificationBulkResource,
            MovieNotificationDefinition>
    {
        public override List<MovieNotificationDefinition> UpdateModel(
            MovieNotificationBulkResource resource,
            List<MovieNotificationDefinition> existingDefinitions)
        {
            if (resource == null)
            {
                return new List<MovieNotificationDefinition>();
            }

            existingDefinitions.ForEach(existing =>
            {
                existing.OnGrab = resource.OnGrab ?? existing.OnGrab;
                existing.OnDownload =
                    resource.OnDownload ?? existing.OnDownload;
                existing.OnUpgrade =
                    resource.OnUpgrade ?? existing.OnUpgrade;
                existing.OnRename =
                    resource.OnRename ?? existing.OnRename;
                existing.OnMovieAdded =
                    resource.OnMovieAdded ?? existing.OnMovieAdded;
                existing.OnMovieDelete =
                    resource.OnMovieDelete ?? existing.OnMovieDelete;
                existing.OnMovieFileDelete =
                    resource.OnMovieFileDelete ??
                    existing.OnMovieFileDelete;
                existing.OnMovieFileDeleteForUpgrade =
                    resource.OnMovieFileDeleteForUpgrade ??
                    existing.OnMovieFileDeleteForUpgrade;
                existing.OnHealthIssue =
                    resource.OnHealthIssue ?? existing.OnHealthIssue;
                existing.IncludeHealthWarnings =
                    resource.IncludeHealthWarnings ??
                    existing.IncludeHealthWarnings;
                existing.OnHealthRestored =
                    resource.OnHealthRestored ??
                    existing.OnHealthRestored;
                existing.OnApplicationUpdate =
                    resource.OnApplicationUpdate ??
                    existing.OnApplicationUpdate;
            });

            return existingDefinitions;
        }
    }
}
