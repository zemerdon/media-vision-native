using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies;

public class MovieIndexerConfigResource : RestResource
{
    public int MinimumAge { get; set; }
    public int Retention { get; set; }
    public int MaximumSize { get; set; }
    public int RssSyncInterval { get; set; }
    public bool AutoRssGapRecovery { get; set; }
    public int RssGapRecoveryMaxSearches { get; set; } = 5;
    public int RssGapRecoveryCooldownMinutes { get; set; } = 180;
    public bool RssGapRecoveryAutoGrab { get; set; }
    public bool PreferIndexerFlags { get; set; }
    public int AvailabilityDelay { get; set; }
    public bool AllowHardcodedSubs { get; set; }
    public string WhitelistedHardcodedSubs { get; set; }
}
