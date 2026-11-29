using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Http;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource;
using Newtonsoft.Json;

namespace MediaVision.Core.Movies.Collections;

public class MovieCollectionLookupResult
{
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public string Overview { get; set; }
    public List<MediaCover.MediaCover> Images { get; set; } = new();
    public List<MovieCollectionMember> Members { get; set; } = new();
}

public interface IMovieCollectionMetadataLookup
{
    MovieCollectionLookupResult Get(int tmdbId);
}

public class MovieCollectionMetadataLookup :
    IMovieCollectionMetadataLookup
{
    private const string CompatibilityMetadataBaseUrl =
        "https://api.radarr.video";

    private readonly IHttpClient _httpClient;

    public MovieCollectionMetadataLookup(IHttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public MovieCollectionLookupResult Get(int tmdbId)
    {
        if (tmdbId <= 0)
        {
            return null;
        }

        var request = new HttpRequestBuilder(CompatibilityMetadataBaseUrl)
            .Resource($"v1/movie/collection/{tmdbId}")
            .Accept(HttpAccept.Json)
            .Build();

        request.AllowAutoRedirect = true;
        request.SuppressHttpError = true;
        request.LogResponseContent = false;

        var response = _httpClient.Get(request);
        if (response.HasHttpError)
        {
            throw new InvalidOperationException(
                $"Optional Movie collection metadata returned HTTP {(int)response.StatusCode} for TMDB collection {tmdbId}");
        }

        var resource =
            JsonConvert.DeserializeObject<CollectionResource>(
                response.Content);

        if (resource == null)
        {
            return null;
        }

        return new MovieCollectionLookupResult
        {
            TmdbId = resource.TmdbId,
            Title = resource.Name?.Trim(),
            Overview = resource.Overview,
            Images = (resource.Images ?? new List<ImageResource>())
                .Select(MapImage)
                .Where(image => image != null)
                .ToList(),
            Members = (resource.Parts ?? new List<MovieResource>())
                .Select(MapMember)
                .Where(member => member != null)
                .ToList()
        };
    }

    private static MovieCollectionMember MapMember(
        MovieResource resource)
    {
        if (resource == null ||
            string.IsNullOrWhiteSpace(resource.Title))
        {
            return null;
        }

        var movie = new Movie
        {
            ImdbId = Parser.Parser.NormalizeImdbId(resource.ImdbId),
            TmdbId = resource.TmdbId,
            MetadataSource = resource.TmdbId > 0
                ? MovieMetadataSource.Tmdb
                : MovieMetadataSource.Imdb,
            Title = resource.Title,
            Year = resource.Year,
            Runtime = resource.Runtime,
            Overview = resource.Overview,
            InCinemas = resource.InCinema,
            PhysicalRelease = resource.PhysicalRelease,
            DigitalRelease = resource.DigitalRelease,
            Genres = resource.Genres ?? new List<string>(),
            Images = (resource.Images ?? new List<ImageResource>())
                .Select(MapImage)
                .Where(image => image != null)
                .ToList()
        };

        movie.UpdateStatus();

        return new MovieCollectionMember
        {
            ImdbId = movie.ImdbId,
            TmdbId = movie.TmdbId,
            Title = movie.Title,
            Year = movie.Year,
            Runtime = movie.Runtime,
            Overview = movie.Overview,
            Status = movie.Status,
            InCinemas = movie.InCinemas,
            PhysicalRelease = movie.PhysicalRelease,
            DigitalRelease = movie.DigitalRelease,
            Genres = movie.Genres,
            Images = movie.Images
        };
    }

    private static MediaCover.MediaCover MapImage(ImageResource resource)
    {
        if (resource == null ||
            string.IsNullOrWhiteSpace(resource.Url))
        {
            return null;
        }

        if (!Enum.TryParse<MediaCoverTypes>(
                resource.CoverType,
                true,
                out var coverType))
        {
            return null;
        }

        return new MediaCover.MediaCover
        {
            CoverType = coverType,
            RemoteUrl = resource.Url
        };
    }

    private sealed class CollectionResource
    {
        public string Name { get; set; }
        public string Overview { get; set; }
        public int TmdbId { get; set; }
        public List<ImageResource> Images { get; set; }
        public List<MovieResource> Parts { get; set; }
    }

    private sealed class MovieResource
    {
        public int TmdbId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public int Runtime { get; set; }
        public string Overview { get; set; }
        public DateTime? InCinema { get; set; }
        public DateTime? PhysicalRelease { get; set; }
        public DateTime? DigitalRelease { get; set; }
        public List<string> Genres { get; set; }
        public List<ImageResource> Images { get; set; }
    }

    private sealed class ImageResource
    {
        public string CoverType { get; set; }
        public string Url { get; set; }
    }
}
