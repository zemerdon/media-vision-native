using FluentValidation;
using MediaVision.Core.Indexers;
using MediaVision.Core.Validation;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V3.Indexers
{
    [V3ApiController]
    public class IndexerController : ProviderControllerBase<IndexerResource, IndexerBulkResource, IIndexer, IndexerDefinition>
    {
        public static readonly IndexerResourceMapper ResourceMapper = new();
        public static readonly IndexerBulkResourceMapper BulkResourceMapper = new();

        private readonly IndexerFactory _indexerFactory;

        public IndexerController(IBroadcastSignalRMessage signalRBroadcaster,
            IndexerFactory indexerFactory,
            DownloadClientExistsValidator downloadClientExistsValidator)
            : base(signalRBroadcaster, indexerFactory, "indexer", ResourceMapper, BulkResourceMapper)
        {
            _indexerFactory = indexerFactory;
            SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
            SharedValidator.RuleFor(c => c.SeasonSearchMaximumSingleEpisodeAge).GreaterThanOrEqualTo(0);
            SharedValidator.RuleFor(c => c.DownloadClientId).SetValidator(downloadClientExistsValidator);
        }

        protected override IndexerDefinition FindExistingForIdempotentCreate(IndexerResource resource)
        {
            return ProwlarrIndexerSyncAdoption.FindMatch(resource, _indexerFactory.All());
        }

        protected override IndexerDefinition FindExistingForIdempotentUpdate(int routeId, IndexerResource resource)
        {
            return ProwlarrIndexerSyncAdoption.FindUpdateMatch(routeId, resource, _indexerFactory.All());
        }
    }
}
