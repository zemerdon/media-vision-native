using FluentValidation;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.Http.Validation;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("config/movie-indexer")]
public class MovieIndexerConfigController : RestController<MovieIndexerConfigResource>
{
    private readonly IMovieIndexerConfigService _configService;

    public MovieIndexerConfigController(IMovieIndexerConfigService configService)
    {
        _configService = configService;

        SharedValidator.RuleFor(resource => resource.MinimumAge)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.Retention)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.MaximumSize)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.RssSyncInterval)
            .IsValidRssSyncInterval();
    }

    protected override MovieIndexerConfigResource GetResourceById(int id)
    {
        return GetConfig();
    }

    [HttpGet]
    [Produces("application/json")]
    public MovieIndexerConfigResource GetConfig()
    {
        var config = _configService.GetConfig();

        return new MovieIndexerConfigResource
        {
            Id = config.Id,
            MinimumAge = config.MinimumAge,
            Retention = config.Retention,
            MaximumSize = config.MaximumSize,
            RssSyncInterval = config.RssSyncInterval,
            PreferIndexerFlags = config.PreferIndexerFlags,
            AvailabilityDelay = config.AvailabilityDelay,
            AllowHardcodedSubs = config.AllowHardcodedSubs,
            WhitelistedHardcodedSubs = config.WhitelistedHardcodedSubs
        };
    }

    [RestPutById]
    public ActionResult<MovieIndexerConfigResource> Update(
        [FromBody] MovieIndexerConfigResource resource)
    {
        _configService.Save(new MovieIndexerConfig
        {
            Id = resource.Id,
            MinimumAge = resource.MinimumAge,
            Retention = resource.Retention,
            MaximumSize = resource.MaximumSize,
            RssSyncInterval = resource.RssSyncInterval,
            PreferIndexerFlags = resource.PreferIndexerFlags,
            AvailabilityDelay = resource.AvailabilityDelay,
            AllowHardcodedSubs = resource.AllowHardcodedSubs,
            WhitelistedHardcodedSubs = resource.WhitelistedHardcodedSubs ?? string.Empty
        });

        return Accepted(resource.Id);
    }
}
