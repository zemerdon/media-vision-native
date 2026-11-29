using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Collections;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Collections;

public class MovieCollectionMemberResource : RestResource
{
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
    public List<MediaCover> Images { get; set; }
    public int? ExistingMovieId { get; set; }
    public bool IsExisting { get; set; }
    public bool IsExcluded { get; set; }
    public bool CanAdd { get; set; }
}

public class MovieCollectionResource : RestResource
{
    public int? TmdbId { get; set; }
    public string Title { get; set; }
    public string SortTitle { get; set; }
    public string Overview { get; set; }
    public bool Monitored { get; set; }
    public int QualityProfileId { get; set; }
    public int RootFolderId { get; set; }
    public string RootFolderPath { get; set; }
    public bool SearchOnAdd { get; set; }
    public MovieStatusType MinimumAvailability { get; set; }
    public DateTime? LastInfoSync { get; set; }
    public List<MediaCover> Images { get; set; }
    public DateTime Added { get; set; }
    public HashSet<int> Tags { get; set; }
    public List<MovieCollectionMemberResource> Movies { get; set; }
    public int MissingMovies { get; set; }
}

public static class MovieCollectionResourceMapper
{
    public static MovieCollectionResource ToResource(
        this MovieCollection model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieCollectionResource
        {
            Id = model.Id,
            TmdbId = model.TmdbId,
            Title = model.Title,
            SortTitle = model.SortTitle,
            Overview = model.Overview,
            Monitored = model.Monitored,
            QualityProfileId = model.QualityProfileId,
            RootFolderId = model.RootFolderId,
            SearchOnAdd = model.SearchOnAdd,
            MinimumAvailability = model.MinimumAvailability,
            LastInfoSync = model.LastInfoSync,
            Images = model.Images ?? new List<MediaCover>(),
            Added = model.Added,
            Tags = new HashSet<int>(model.Tags ?? new HashSet<int>()),
            Movies = new List<MovieCollectionMemberResource>()
        };
    }

    public static MovieCollection ApplyToModel(
        this MovieCollectionResource resource,
        MovieCollection model)
    {
        model.Monitored = resource.Monitored;
        model.QualityProfileId = resource.QualityProfileId;
        model.RootFolderId = resource.RootFolderId;
        model.SearchOnAdd = resource.SearchOnAdd;
        model.MinimumAvailability = resource.MinimumAvailability;
        model.Tags = new HashSet<int>(
            resource.Tags ?? new HashSet<int>());

        return model;
    }

    public static List<MovieCollectionResource> ToResource(
        this IEnumerable<MovieCollection> models)
    {
        return models.Select(ToResource).ToList();
    }
}
