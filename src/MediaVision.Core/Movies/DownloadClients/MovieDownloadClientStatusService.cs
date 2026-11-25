using System;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Download;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;
using NLog;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadClientStatusService : IProviderStatusServiceBase<MovieDownloadClientStatus>
    {
    }

    public class MovieDownloadClientStatusService : ProviderStatusServiceBase<IMovieDownloadClient, MovieDownloadClientStatus>, IMovieDownloadClientStatusService
    {
        public MovieDownloadClientStatusService(
            IMovieDownloadClientStatusRepository providerStatusRepository,
            IEventAggregator eventAggregator,
            IRuntimeInfo runtimeInfo,
            Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
            MinimumTimeSinceInitialFailure = TimeSpan.FromMinutes(5);
            MaximumEscalationLevel = 5;
        }
    }
}
