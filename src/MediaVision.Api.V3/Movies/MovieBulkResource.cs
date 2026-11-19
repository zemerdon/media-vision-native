using System.Collections.Generic;
using MediaVision.Core.Movies;

namespace MediaVision.Api.V3.Movies
{
    public class MovieBulkResource
    {
        public List<int> MovieIds { get; set; } = new List<int>();
        public bool? Monitored { get; set; }
        public MovieStatusType? MinimumAvailability { get; set; }
        public int? QualityProfileId { get; set; }
        public HashSet<int> Tags { get; set; }
        public string ApplyTags { get; set; }
        public bool DeleteFiles { get; set; }
    }
}
