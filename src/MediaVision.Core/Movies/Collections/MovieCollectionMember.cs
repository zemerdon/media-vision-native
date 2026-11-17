using System;
using System.Collections.Generic;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Collections;

public class MovieCollectionMember : ModelBase
{
    public MovieCollectionMember()
    {
        Genres = new List<string>();
        Images = new List<MediaCover.MediaCover>();
    }

    public int MovieCollectionId { get; set; }
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
    public MovieStatusType Status { get; set; }
    public DateTime? InCinemas { get; set; }
    public DateTime? PhysicalRelease { get; set; }
    public DateTime? DigitalRelease { get; set; }
    public string Overview { get; set; }
    public int Runtime { get; set; }
    public List<string> Genres { get; set; }
    public List<MediaCover.MediaCover> Images { get; set; }
}
