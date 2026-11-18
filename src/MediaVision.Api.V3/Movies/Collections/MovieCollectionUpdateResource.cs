using System.Collections.Generic;
using MediaVision.Core.Movies;

namespace MediaVision.Api.V3.Movies.Collections;

public class MovieCollectionUpdateResource
{
    public List<int> CollectionIds { get; set; } = new();
    public bool? Monitored { get; set; }
    public bool? MonitorMovies { get; set; }
    public bool? SearchOnAdd { get; set; }
    public int? QualityProfileId { get; set; }
    public int? RootFolderId { get; set; }
    public MovieStatusType? MinimumAvailability { get; set; }
    public HashSet<int> Tags { get; set; }
    public string ApplyTags { get; set; }
}
