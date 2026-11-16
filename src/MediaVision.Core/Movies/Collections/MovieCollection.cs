using System;
using System.Collections.Generic;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Collections;

public class MovieCollection : ModelBase
{
    public MovieCollection()
    {
        Images = new List<MediaCover.MediaCover>();
        Tags = new HashSet<int>();
    }

    public int? TmdbId { get; set; }
    public string Title { get; set; }
    public string CleanTitle { get; set; }
    public string SortTitle { get; set; }
    public string Overview { get; set; }
    public bool Monitored { get; set; }
    public int QualityProfileId { get; set; }
    public int RootFolderId { get; set; }
    public bool SearchOnAdd { get; set; }
    public MovieStatusType MinimumAvailability { get; set; }
    public DateTime? LastInfoSync { get; set; }
    public List<MediaCover.MediaCover> Images { get; set; }
    public DateTime Added { get; set; }
    public HashSet<int> Tags { get; set; }
}
