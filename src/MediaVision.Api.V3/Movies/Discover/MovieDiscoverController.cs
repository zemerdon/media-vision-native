using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.Discover;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Discover;

[V3ApiController("movie/discover")]
public class MovieDiscoverController : Controller
{
    private readonly IMovieDiscoverService _discoverService;
    private readonly IMovieImportListFactory _importListFactory;

    public MovieDiscoverController(
        IMovieDiscoverService discoverService,
        IMovieImportListFactory importListFactory)
    {
        _discoverService = discoverService;
        _importListFactory = importListFactory;
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieDiscoverResource> GetDiscoverMovies()
    {
        var names = _importListFactory.All()
            .ToDictionary(
                definition => definition.Id,
                definition => definition.Name);

        return _discoverService.All()
            .Select(item => new MovieDiscoverResource
            {
                ImdbId = item.ImdbId,
                TmdbId = item.TmdbId,
                Title = item.Title,
                Year = item.Year,
                ReleaseDate = item.ReleaseDate,
                ListIds = new HashSet<int>(item.ListIds),
                Lists = item.ListIds
                    .Where(names.ContainsKey)
                    .Select(id => names[id])
                    .OrderBy(name => name)
                    .ToList(),
                ExistingMovieId = item.ExistingMovieId,
                IsExisting = item.IsExisting,
                IsExcluded = item.IsExcluded,
                CanAdd = item.CanAdd,
                NeedsImdbResolution =
                    item.NeedsImdbResolution
            })
            .ToList();
    }

    [HttpPost("add")]
    [Consumes("application/json")]
    [Produces("application/json")]
    public MovieResource Add(
        [FromBody] MovieDiscoverAddResource resource)
    {
        return _discoverService.Add(resource.ToModel())
            .ToResource();
    }

    [HttpPost("exclude")]
    [Consumes("application/json")]
    [Produces("application/json")]
    public MovieImportListExclusionResource Exclude(
        [FromBody] MovieDiscoverIdentityResource resource)
    {
        var exclusion =
            _discoverService.Exclude(resource.ToModel());

        return new MovieImportListExclusionResource
        {
            Id = exclusion.Id,
            ImdbId = exclusion.ImdbId,
            TmdbId = exclusion.TmdbId,
            Title = exclusion.Title,
            Year = exclusion.Year
        };
    }

    [HttpPost("refresh")]
    public void Refresh()
    {
        _discoverService.Refresh();
    }
}
