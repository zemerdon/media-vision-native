using MediaVision.Common.Extensions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Localization;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ProviderAddedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderUpdatedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderDeletedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderStatusChangedEvent<IIndexer>))]
    public class IndexerRssCheck : HealthCheckBase
    {
        private readonly IIndexerFactory _indexerFactory;

        public IndexerRssCheck(IIndexerFactory indexerFactory, ILocalizationService localizationService)
            : base(localizationService)
        {
            _indexerFactory = indexerFactory;
        }

        public override HealthCheck Check()
        {
            var enabled = _indexerFactory.RssEnabled(false);

            if (enabled.Empty())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    HealthCheckReason.IndexerRssNoIndexersEnabled,
                    _localizationService.GetLocalizedString("IndexerRssNoIndexersEnabledHealthCheckMessage"),
                    "https://github.com/zemerdon/media-vision/issues");
            }

            var active = _indexerFactory.RssEnabled(true);

            if (active.Empty())
            {
                 return new HealthCheck(GetType(),
                     HealthCheckResult.Warning,
                     HealthCheckReason.IndexerRssNoIndexersAvailable,
                     _localizationService.GetLocalizedString("IndexerRssNoIndexersAvailableHealthCheckMessage"),
                     "#indexers-are-unavailable-due-to-failures");
            }

            return new HealthCheck(GetType());
        }
    }
}
