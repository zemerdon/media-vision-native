using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("movie/importlistexclusion")]
public class MovieImportListExclusionController :
    RestController<MovieImportListExclusionResource>
{
    private readonly IMovieImportListExclusionService _service;

    public MovieImportListExclusionController(
        IMovieImportListExclusionService service)
    {
        _service = service;

        SharedValidator.RuleFor(resource => resource.ImdbId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(IsValidImdbId)
            .WithMessage("Enter a valid IMDb title ID such as tt0111161.")
            .Must((resource, imdbId) =>
                !HasDuplicateImdbId(resource.Id, imdbId))
            .WithMessage("This Movie exclusion has already been added.");

        SharedValidator.RuleFor(resource => resource.Title)
            .NotEmpty();
    }

    protected override MovieImportListExclusionResource GetResourceById(int id)
    {
        return ToResource(_service.Get(id));
    }

    [HttpGet]
    public List<MovieImportListExclusionResource> GetAll()
    {
        return _service.All().Select(ToResource).ToList();
    }

    [RestPostById]
    public ActionResult<MovieImportListExclusionResource> Create(
        [FromBody] MovieImportListExclusionResource resource)
    {
        return Created(_service.Add(ToModel(resource)).Id);
    }

    [RestPutById]
    public ActionResult<MovieImportListExclusionResource> Update(
        [FromBody] MovieImportListExclusionResource resource)
    {
        _service.Update(ToModel(resource));
        return Accepted(resource.Id);
    }

    [RestDeleteById]
    public void Delete(int id)
    {
        _service.Delete(id);
    }

    [HttpDelete("bulk")]
    public object DeleteBulk(
        [FromBody] MovieImportListExclusionBulkResource resource)
    {
        _service.Delete(resource.Ids.ToList());
        return new { };
    }

    private bool HasDuplicateImdbId(int id, string imdbId)
    {
        var normalized = NormalizeImdbId(imdbId);
        if (normalized == null)
        {
            return false;
        }

        return _service.All().Any(exclusion =>
            exclusion.Id != id &&
            exclusion.ImdbId == normalized);
    }

    private static bool IsValidImdbId(string imdbId)
    {
        return NormalizeImdbId(imdbId) != null;
    }

    private static string NormalizeImdbId(string imdbId)
    {
        return MediaVision.Core.Parser.Parser.NormalizeImdbId(
            imdbId?.Trim().ToLowerInvariant());
    }

    private static MovieImportListExclusionResource ToResource(
        MovieImportListExclusion exclusion)
    {
        return new MovieImportListExclusionResource
        {
            Id = exclusion.Id,
            ImdbId = exclusion.ImdbId,
            TmdbId = exclusion.TmdbId,
            Title = exclusion.Title,
            Year = exclusion.Year
        };
    }

    private static MovieImportListExclusion ToModel(
        MovieImportListExclusionResource resource)
    {
        return new MovieImportListExclusion
        {
            Id = resource.Id,
            ImdbId = resource.ImdbId,
            TmdbId = resource.TmdbId,
            Title = resource.Title,
            Year = resource.Year
        };
    }
}

public class MovieImportListExclusionBulkResource
{
    public HashSet<int> Ids { get; set; } = new();
}
