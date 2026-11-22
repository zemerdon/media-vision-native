using FluentValidation;
using MediaVision.Api.V5.Provider;
using MediaVision.Core.Download;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V5.DownloadClient;

[V5ApiController]
public class DownloadClientController : ProviderControllerBase<DownloadClientResource, DownloadClientBulkResource, IDownloadClient, DownloadClientDefinition>
{
    protected override bool IsSupportedProvider(string? implementation)
    {
        return MediaVision.Core.Download.DownloadClientFactory.IsSupportedImplementation(implementation ?? string.Empty);
    }

    public static readonly DownloadClientResourceMapper ResourceMapper = new();
    public static readonly DownloadClientBulkResourceMapper BulkResourceMapper = new();

    public DownloadClientController(IBroadcastSignalRMessage signalRBroadcaster, IDownloadClientFactory downloadClientFactory)
        : base(signalRBroadcaster, downloadClientFactory, "downloadclient", ResourceMapper, BulkResourceMapper)
    {
        SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
    }
}
