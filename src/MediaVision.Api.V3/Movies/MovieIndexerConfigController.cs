using System.Collections.Generic;
using FluentValidation;
using MediaVision.Core.Indexers.Recovery;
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
    private readonly IRssGapRecoveryStore _recovery;

    public MovieIndexerConfigController(IMovieIndexerConfigService configService, IRssGapRecoveryStore recovery)
    {
        _configService = configService;
        _recovery = recovery;

        SharedValidator.RuleFor(resource => resource.MinimumAge)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.Retention)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.MaximumSize)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.RssSyncInterval)
            .IsValidRssSyncInterval();
        SharedValidator.RuleFor(resource => resource.RssGapRecoveryMaxSearches)
            .InclusiveBetween(1, 25);
        SharedValidator.RuleFor(resource => resource.RssGapRecoveryCooldownMinutes)
            .InclusiveBetween(15, 1440);
    }

    [HttpGet("rss-gap-recovery")]
    public List<RssGapRecoveryRecord> RecentRecovery()
    {
        // Strictly the Movies history; never use Series state.
        return _recovery.Recent(true);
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
            AutoRssGapRecovery = config.AutoRssGapRecovery,
            RssGapRecoveryMaxSearches = config.RssGapRecoveryMaxSearches,
            RssGapRecoveryCooldownMinutes = config.RssGapRecoveryCooldownMinutes,
            RssGapRecoveryAutoGrab = config.RssGapRecoveryAutoGrab,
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
            AutoRssGapRecovery = resource.AutoRssGapRecovery,
            RssGapRecoveryMaxSearches = resource.RssGapRecoveryMaxSearches,
            RssGapRecoveryCooldownMinutes = resource.RssGapRecoveryCooldownMinutes,
            RssGapRecoveryAutoGrab = resource.RssGapRecoveryAutoGrab,
            PreferIndexerFlags = resource.PreferIndexerFlags,
            AvailabilityDelay = resource.AvailabilityDelay,
            AllowHardcodedSubs = resource.AllowHardcodedSubs,
            WhitelistedHardcodedSubs = resource.WhitelistedHardcodedSubs ?? string.Empty
        });

        return Accepted(resource.Id);
    }
}
