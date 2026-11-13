using System.Collections.Generic;
namespace MediaVision.Core.Notifications.Trakt.Resource
{
    public class TraktShowResource
    {
        public string Title { get; set; }
        public int? Year { get; set; }
        public TraktShowIdsResource Ids { get; set; }
        public List<TraktSeasonResource> Seasons { get; set; }
    }
}
