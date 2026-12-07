using System.Collections.Generic;
using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Core.Indexers.Recovery;
using MediaVision.Http;
using MediaVision.Http.Validation;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Config
{
    [V3ApiController("config/indexer")]
    public class IndexerConfigController : ConfigController<IndexerConfigResource>
    {
        private readonly IRssGapRecoveryStore _recovery;

        public IndexerConfigController(IConfigService configService, IRssGapRecoveryStore recovery)
            : base(configService)
        {
            _recovery = recovery;
            SharedValidator.RuleFor(c => c.MinimumAge)
                           .GreaterThanOrEqualTo(0);

            SharedValidator.RuleFor(c => c.Retention)
                           .GreaterThanOrEqualTo(0);

            SharedValidator.RuleFor(c => c.RssSyncInterval)
                           .IsValidRssSyncInterval();
            SharedValidator.RuleFor(c => c.RssGapRecoveryMaxSearches)
                           .InclusiveBetween(1, 25);
            SharedValidator.RuleFor(c => c.RssGapRecoveryCooldownMinutes)
                           .InclusiveBetween(15, 1440);
        }

        [HttpGet("rss-gap-recovery")]
        public List<RssGapRecoveryRecord> RecentRecovery()
        {
            // Strictly the Series history; never use Movie history.
            return _recovery.Recent(false);
        }

        protected override IndexerConfigResource ToResource(IConfigService model)
        {
            return IndexerConfigResourceMapper.ToResource(model);
        }
    }
}
