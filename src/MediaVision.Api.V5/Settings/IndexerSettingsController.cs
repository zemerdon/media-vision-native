using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Http;
using MediaVision.Http.Validation;

namespace MediaVision.Api.V5.Settings
{
    [V5ApiController("settings/indexer")]
    public class IndexerSettingsController : SettingsController<IndexerSettingsResource>
    {
        public IndexerSettingsController(IConfigFileProvider configFileProvider,
            IConfigService configService)
            : base(configFileProvider, configService)
        {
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

        protected override IndexerSettingsResource ToResource(IConfigFileProvider configFile, IConfigService model)
        {
            return IndexerConfigResourceMapper.ToResource(model);
        }
    }
}
