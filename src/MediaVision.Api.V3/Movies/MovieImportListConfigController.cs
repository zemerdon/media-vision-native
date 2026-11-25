using FluentValidation;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("config/movie-import-list")]
public class MovieImportListConfigController :
    RestController<MovieImportListConfigResource>
{
    private readonly IMovieImportListConfigService _configService;

    public MovieImportListConfigController(
        IMovieImportListConfigService configService)
    {
        _configService = configService;

        SharedValidator.RuleFor(resource => resource.CleanLibraryLevel)
            .InclusiveBetween(
                (int)MovieImportListCleanLibraryLevel.Disabled,
                (int)MovieImportListCleanLibraryLevel.RemoveAndDelete);
    }

    protected override MovieImportListConfigResource GetResourceById(int id)
    {
        return GetConfig();
    }

    [HttpGet]
    public MovieImportListConfigResource GetConfig()
    {
        return ToResource(_configService.GetConfig());
    }

    [RestPutById]
    public ActionResult<MovieImportListConfigResource> Update(
        [FromBody] MovieImportListConfigResource resource)
    {
        _configService.Save(new MovieImportListConfig
        {
            Id = resource.Id,
            CleanLibraryLevel =
                (MovieImportListCleanLibraryLevel)resource.CleanLibraryLevel
        });

        return Accepted(resource.Id);
    }

    private static MovieImportListConfigResource ToResource(
        MovieImportListConfig config)
    {
        return new MovieImportListConfigResource
        {
            Id = config.Id,
            CleanLibraryLevel = (int)config.CleanLibraryLevel
        };
    }
}
