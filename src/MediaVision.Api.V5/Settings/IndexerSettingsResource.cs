using MediaVision.Core.Configuration;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Settings
{
    public class IndexerSettingsResource : RestResource
    {
        public int MinimumAge { get; set; }
        public int Retention { get; set; }
        public int MaximumSize { get; set; }
        public int RssSyncInterval { get; set; }
        public bool AutoRssGapRecovery { get; set; }
        public int RssGapRecoveryMaxSearches { get; set; } = 5;
        public int RssGapRecoveryCooldownMinutes { get; set; } = 180;
        public bool RssGapRecoveryAutoGrab { get; set; }
    }

    public static class IndexerConfigResourceMapper
    {
        public static IndexerSettingsResource ToResource(IConfigService model)
        {
            return new IndexerSettingsResource
            {
                MinimumAge = model.MinimumAge,
                Retention = model.Retention,
                MaximumSize = model.MaximumSize,
                RssSyncInterval = model.RssSyncInterval,
                AutoRssGapRecovery = model.AutoRssGapRecovery,
                RssGapRecoveryMaxSearches = model.RssGapRecoveryMaxSearches,
                RssGapRecoveryCooldownMinutes = model.RssGapRecoveryCooldownMinutes,
                RssGapRecoveryAutoGrab = model.RssGapRecoveryAutoGrab
            };
        }
    }
}
