using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Localization;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ProviderUpdatedEvent<IMovieIndexer>))]
    [CheckOn(typeof(ProviderDeletedEvent<IMovieIndexer>))]
    [CheckOn(typeof(ProviderStatusChangedEvent<IMovieIndexer>))]
    public class MovieIndexerStatusCheck : HealthCheckBase
    {
        private readonly IMovieIndexerFactory _providerFactory;
        private readonly IMovieIndexerStatusService _providerStatusService;

        public MovieIndexerStatusCheck(IMovieIndexerFactory providerFactory, IMovieIndexerStatusService providerStatusService, ILocalizationService localizationService)
            : base(localizationService)
        {
            _providerFactory = providerFactory;
            _providerStatusService = providerStatusService;
        }

        public override HealthCheck Check()
        {
            var enabledProviders = _providerFactory.GetAvailableProviders();
            var backOffProviders = enabledProviders.Join(_providerStatusService.GetBlockedProviders(),
                    i => i.Definition.Id,
                    s => s.ProviderId,
                    (i, s) => new { Provider = i, Status = s })
                .Where(p => p.Status.InitialFailure.HasValue &&
                            p.Status.InitialFailure.Value.After(DateTime.UtcNow.AddHours(-6)))
                .ToList();

            if (backOffProviders.Empty())
            {
                return new HealthCheck(GetType());
            }

            if (backOffProviders.Count == enabledProviders.Count)
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    HealthCheckReason.MovieIndexerStatusAllUnavailable,
                    "Movies: " + _localizationService.GetLocalizedString("IndexerStatusAllUnavailableHealthCheckMessage"),
                    "#indexers-are-unavailable-due-to-failures");
            }

            return new HealthCheck(GetType(),
                HealthCheckResult.Warning,
                HealthCheckReason.MovieIndexerStatusUnavailable,
                "Movies: " + _localizationService.GetLocalizedString("IndexerStatusUnavailableHealthCheckMessage", new Dictionary<string, object>
                {
                    { "indexerNames", string.Join(", ", backOffProviders.Select(v => v.Provider.Definition.Name)) }
                }),
                "#indexers-are-unavailable-due-to-failures");
        }
    }
}
