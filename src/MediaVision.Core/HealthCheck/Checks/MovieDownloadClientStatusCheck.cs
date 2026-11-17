using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Localization;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ProviderUpdatedEvent<IMovieDownloadClient>))]
    [CheckOn(typeof(ProviderDeletedEvent<IMovieDownloadClient>))]
    [CheckOn(typeof(ProviderStatusChangedEvent<IMovieDownloadClient>))]
    public class MovieDownloadClientStatusCheck : HealthCheckBase
    {
        private readonly IMovieDownloadClientFactory _providerFactory;
        private readonly IMovieDownloadClientStatusService _providerStatusService;

        public MovieDownloadClientStatusCheck(IMovieDownloadClientFactory providerFactory, IMovieDownloadClientStatusService providerStatusService, ILocalizationService localizationService)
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
                .ToList();

            if (backOffProviders.Empty())
            {
                return new HealthCheck(GetType());
            }

            if (backOffProviders.Count == enabledProviders.Count)
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    HealthCheckReason.MovieDownloadClientStatusAllClients,
                    "Movies: " + _localizationService.GetLocalizedString("DownloadClientStatusAllClientHealthCheckMessage"),
                    "#download-clients-are-unavailable-due-to-failures");
            }

            return new HealthCheck(GetType(),
                HealthCheckResult.Warning,
                HealthCheckReason.MovieDownloadClientStatusSingleClient,
                "Movies: " + _localizationService.GetLocalizedString("DownloadClientStatusSingleClientHealthCheckMessage", new Dictionary<string, object>
                {
                    { "downloadClientNames", string.Join(", ", backOffProviders.Select(v => v.Provider.Definition.Name)) }
                }),
                "#download-clients-are-unavailable-due-to-failures");
        }
    }
}
