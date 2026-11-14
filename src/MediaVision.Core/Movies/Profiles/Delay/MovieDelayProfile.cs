using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Indexers;

namespace MediaVision.Core.Movies.Profiles.Delay;

public class MovieDelayProfile : ModelBase
{
    public static MovieDelayProfile Default => new()
    {
        Id = 1,
        EnableUsenet = true,
        EnableTorrent = true,
        PreferredProtocol = DownloadProtocol.Usenet,
        UsenetDelay = 0,
        TorrentDelay = 0,
        Order = int.MaxValue,
        BypassIfHighestQuality = true,
        BypassIfAboveCustomFormatScore = false,
        MinimumCustomFormatScore = 0,
        Tags = new HashSet<int>()
    };

    public bool EnableUsenet { get; set; }
    public bool EnableTorrent { get; set; }
    public DownloadProtocol PreferredProtocol { get; set; }
    public int UsenetDelay { get; set; }
    public int TorrentDelay { get; set; }
    public int Order { get; set; }
    public bool BypassIfHighestQuality { get; set; }
    public bool BypassIfAboveCustomFormatScore { get; set; }
    public int MinimumCustomFormatScore { get; set; }
    public HashSet<int> Tags { get; set; } = new();

    public int GetProtocolDelay(DownloadProtocol protocol)
    {
        return protocol == DownloadProtocol.Torrent
            ? TorrentDelay
            : UsenetDelay;
    }
}
