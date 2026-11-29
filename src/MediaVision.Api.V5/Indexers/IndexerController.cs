using FluentValidation;
using MediaVision.Api.V5.Provider;
using MediaVision.Core.Indexers;
using MediaVision.Core.Validation;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V5.Indexers;

[V5ApiController]
public class IndexerController : ProviderControllerBase<IndexerResource, IndexerBulkResource, IIndexer, IndexerDefinition>
{
    public static readonly IndexerResourceMapper ResourceMapper = new();
    public static readonly IndexerBulkResourceMapper BulkResourceMapper = new();

    public IndexerController(IBroadcastSignalRMessage signalRBroadcaster,
        IndexerFactory indexerFactory,
        DownloadClientExistsValidator downloadClientExistsValidator)
        : base(signalRBroadcaster, indexerFactory, "indexer", ResourceMapper, BulkResourceMapper)
    {
        SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
        SharedValidator.RuleFor(c => c.SeasonSearchMaximumSingleEpisodeAge).GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(c => c.DownloadClientId).SetValidator(downloadClientExistsValidator);
    }
}
