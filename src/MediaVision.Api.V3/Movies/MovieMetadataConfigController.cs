using FluentValidation;
using MediaVision.Core.Movies.Metadata;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("config/movie-metadata")]
public class MovieMetadataConfigController :
    RestController<MovieMetadataConfigResource>
{
    private readonly IMovieMetadataConfigService _configService;

    public MovieMetadataConfigController(
        IMovieMetadataConfigService configService)
    {
        _configService = configService;

        SharedValidator.RuleFor(resource => resource.CertificationCountry)
            .Must(MovieCertificationCountries.IsValid);
    }

    protected override MovieMetadataConfigResource GetResourceById(int id)
    {
        return GetConfig();
    }

    [HttpGet]
    [Produces("application/json")]
    public MovieMetadataConfigResource GetConfig()
    {
        var config = _configService.GetConfig();

        return new MovieMetadataConfigResource
        {
            Id = config.Id,
            CertificationCountry = config.CertificationCountry
        };
    }

    [RestPutById]
    public ActionResult<MovieMetadataConfigResource> Update(
        [FromBody] MovieMetadataConfigResource resource)
    {
        _configService.Save(new MovieMetadataConfig
        {
            Id = resource.Id,
            CertificationCountry = resource.CertificationCountry
        });

        return Accepted(resource.Id);
    }
}
