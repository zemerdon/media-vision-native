using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Tags
{
    public class MovieTagDetails : ModelBase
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

        public bool InUse =>
            MovieIds.Any() ||
            IndexerIds.Any() ||
            DownloadClientIds.Any() ||
            ImportListIds.Any() ||
            NotificationIds.Any() ||
            DelayProfileIds.Any() ||
            ReleaseProfileIds.Any() ||
            AutoTaggingIds.Any() ||
            CollectionIds.Any();
    }
}
