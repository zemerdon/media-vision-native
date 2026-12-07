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
    public class IndexerSearchCheck : HealthCheckBase
    {
        private readonly IIndexerFactory _indexerFactory;

        public IndexerSearchCheck(IIndexerFactory indexerFactory, ILocalizationService localizationService)
            : base(localizationService)
        {
            _indexerFactory = indexerFactory;
        }

        public override HealthCheck Check()
        {
            var automaticSearchEnabled = _indexerFactory.AutomaticSearchEnabled(false);

            if (automaticSearchEnabled.Empty())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    HealthCheckReason.IndexerSearchNoAutomatic,
                    _localizationService.GetLocalizedString("IndexerSearchNoAutomaticHealthCheckMessage"),
                    "https://github.com/zemerdon/media-vision/issues");
            }

            var interactiveSearchEnabled = _indexerFactory.InteractiveSearchEnabled(false);

            if (interactiveSearchEnabled.Empty())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    HealthCheckReason.IndexerSearchNoInteractive,
                    _localizationService.GetLocalizedString("IndexerSearchNoInteractiveHealthCheckMessage"),
                    "#no-indexers-available-with-interactive-search-enabled");
            }

            var active = _indexerFactory.AutomaticSearchEnabled(true);

            if (active.Empty())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    HealthCheckReason.IndexerSearchNoAvailableIndexers,
                    _localizationService.GetLocalizedString("IndexerSearchNoAvailableIndexersHealthCheckMessage"),
                    "#indexers-are-unavailable-due-to-failures");
            }

            return new HealthCheck(GetType());
        }
    }
}
