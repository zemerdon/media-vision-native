using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.Tags;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Tags
{
    public class MovieTagDetailsResource : RestResource
    {
        public string Label { get; set; }
        public List<int> MovieIds { get; set; }
        public List<int> IndexerIds { get; set; }
        public List<int> DownloadClientIds { get; set; }
        public List<int> ImportListIds { get; set; }
        public List<int> NotificationIds { get; set; }
        public List<int> DelayProfileIds { get; set; }
        public List<int> ReleaseProfileIds { get; set; }
        public List<int> AutoTaggingIds { get; set; }
        public List<int> CollectionIds { get; set; }
    }

    public static class MovieTagDetailsResourceMapper
    {
        public static MovieTagDetailsResource ToResource(this MovieTagDetails model)
        {
            if (model == null)
            {
                return null;
            }

            return new MovieTagDetailsResource
            {
                Id = model.Id,
                Label = model.Label,
                MovieIds = model.MovieIds,
                IndexerIds = model.IndexerIds,
                DownloadClientIds = model.DownloadClientIds,
                ImportListIds = model.ImportListIds,
                NotificationIds = model.NotificationIds,
                DelayProfileIds = model.DelayProfileIds,
                ReleaseProfileIds = model.ReleaseProfileIds,
                AutoTaggingIds = model.AutoTaggingIds,
                CollectionIds = model.CollectionIds
            };
        }

        public static List<MovieTagDetailsResource> ToResource(
            this IEnumerable<MovieTagDetails> models)
        {
            return models.Select(ToResource).ToList();
        }
    }
}
