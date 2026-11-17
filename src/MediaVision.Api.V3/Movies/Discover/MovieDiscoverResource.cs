using System;
using System.Collections.Generic;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Discover;

namespace MediaVision.Api.V3.Movies.Discover;

public class MovieDiscoverResource
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
    public DateTime? ReleaseDate { get; set; }
    public HashSet<int> ListIds { get; set; }
    public List<string> Lists { get; set; }
    public int? ExistingMovieId { get; set; }
    public bool IsExisting { get; set; }
    public bool IsExcluded { get; set; }
    public bool CanAdd { get; set; }
    public bool NeedsImdbResolution { get; set; }
}

public class MovieDiscoverAddResource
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

public class MovieDiscoverIdentityResource
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
}

public static class MovieDiscoverResourceMapper
{
    public static MovieDiscoverAddOptions ToModel(
        this MovieDiscoverAddResource resource)
    {
        return new MovieDiscoverAddOptions
        {
            ImdbId = resource.ImdbId,
            TmdbId = resource.TmdbId,
            Title = resource.Title,
            Year = resource.Year,
            Monitored = resource.Monitored,
            MinimumAvailability = resource.MinimumAvailability,
            QualityProfileId = resource.QualityProfileId,
            RootFolderId = resource.RootFolderId,
            SearchOnAdd = resource.SearchOnAdd,
            Tags = new HashSet<int>(
                resource.Tags ?? new HashSet<int>())
        };
    }

    public static MovieDiscoverIdentity ToModel(
        this MovieDiscoverIdentityResource resource)
    {
        return new MovieDiscoverIdentity
        {
            ImdbId = resource.ImdbId,
            TmdbId = resource.TmdbId,
            Title = resource.Title,
            Year = resource.Year
        };
    }
}
