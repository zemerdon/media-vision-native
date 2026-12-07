using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Indexers;

public class MovieIndexerConfig : ModelBase
{
    public static MovieIndexerConfig Default => new()
    {
        MinimumAge = 0,
        Retention = 0,
        MaximumSize = 0,
        RssSyncInterval = 15,
        AutoRssGapRecovery = false,
        RssGapRecoveryMaxSearches = 5,
        RssGapRecoveryCooldownMinutes = 180,
        RssGapRecoveryAutoGrab = false,
        PreferIndexerFlags = false,
        AvailabilityDelay = 0,
        AllowHardcodedSubs = false,
        WhitelistedHardcodedSubs = string.Empty
    };

    public int MinimumAge { get; set; }
    public int Retention { get; set; }
    public int MaximumSize { get; set; }
    public int RssSyncInterval { get; set; }
    public bool AutoRssGapRecovery { get; set; }
    public int RssGapRecoveryMaxSearches { get; set; }
    public int RssGapRecoveryCooldownMinutes { get; set; }
    public bool RssGapRecoveryAutoGrab { get; set; }
    public bool PreferIndexerFlags { get; set; }
    public int AvailabilityDelay { get; set; }
    public bool AllowHardcodedSubs { get; set; }
    public string WhitelistedHardcodedSubs { get; set; }
}
