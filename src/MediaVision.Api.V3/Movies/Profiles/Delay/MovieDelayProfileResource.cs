using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Profiles.Delay;

public class MovieDelayProfileResource : RestResource
{
    public bool EnableUsenet { get; set; }
    public bool EnableTorrent { get; set; }
    public DownloadProtocol PreferredProtocol { get; set; }
    public int UsenetDelay { get; set; }
    public int TorrentDelay { get; set; }
    public bool BypassIfHighestQuality { get; set; }
    public bool BypassIfAboveCustomFormatScore { get; set; }
    public int MinimumCustomFormatScore { get; set; }
    public int Order { get; set; }
    public HashSet<int> Tags { get; set; }
}

public static class MovieDelayProfileResourceMapper
{
    public static MovieDelayProfileResource ToResource(
        this MovieDelayProfile model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieDelayProfileResource
        {
            Id = model.Id,
            EnableUsenet = model.EnableUsenet,
            EnableTorrent = model.EnableTorrent,
            PreferredProtocol = model.PreferredProtocol,
            UsenetDelay = model.UsenetDelay,
            TorrentDelay = model.TorrentDelay,
            BypassIfHighestQuality = model.BypassIfHighestQuality,
            BypassIfAboveCustomFormatScore =
                model.BypassIfAboveCustomFormatScore,
            MinimumCustomFormatScore = model.MinimumCustomFormatScore,
            Order = model.Order,
            Tags = new HashSet<int>(model.Tags)
        };
    }

    public static MovieDelayProfile ToModel(
        this MovieDelayProfileResource resource)
    {
        if (resource == null)
        {
            return null;
        }

        return new MovieDelayProfile
        {
            Id = resource.Id,
            EnableUsenet = resource.EnableUsenet,
            EnableTorrent = resource.EnableTorrent,
            PreferredProtocol = resource.PreferredProtocol,
            UsenetDelay = resource.UsenetDelay,
            TorrentDelay = resource.TorrentDelay,
            BypassIfHighestQuality = resource.BypassIfHighestQuality,
            BypassIfAboveCustomFormatScore =
                resource.BypassIfAboveCustomFormatScore,
            MinimumCustomFormatScore = resource.MinimumCustomFormatScore,
            Order = resource.Order,
            Tags = new HashSet<int>(
                resource.Tags ?? new HashSet<int>())
        };
    }

    public static List<MovieDelayProfileResource> ToResource(
        this IEnumerable<MovieDelayProfile> models)
    {
        return models.Select(ToResource).ToList();
    }
}
