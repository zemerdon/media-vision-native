using System;
using System.Collections.Generic;

namespace MediaVision.Core.Movies.Discover;

public class MovieDiscoverItem
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
    public DateTime? ReleaseDate { get; set; }
    public HashSet<int> ListIds { get; set; } = new();
    public int? ExistingMovieId { get; set; }
    public bool IsExisting { get; set; }
    public bool IsExcluded { get; set; }
    public bool CanAdd { get; set; }
    public bool NeedsImdbResolution { get; set; }
}

public class MovieDiscoverAddOptions
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
    public bool Monitored { get; set; }
    public MovieStatusType MinimumAvailability { get; set; }
    public int QualityProfileId { get; set; }
    public int RootFolderId { get; set; }
    public bool SearchOnAdd { get; set; }
    public HashSet<int> Tags { get; set; } = new();
}

public class MovieDiscoverIdentity
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
}
