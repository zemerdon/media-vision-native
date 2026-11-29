using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.ThingiProvider.Status;
using NLog;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieIndexerStatusService : IProviderStatusServiceBase<MovieIndexerStatus>
    {
        ReleaseInfo GetLastRssSyncReleaseInfo(int indexerId);
        void UpdateRssSyncStatus(int indexerId, ReleaseInfo releaseInfo);
    }

    public class MovieIndexerStatusService : ProviderStatusServiceBase<IMovieIndexer, MovieIndexerStatus>, IMovieIndexerStatusService
    {
        public MovieIndexerStatusService(
            IMovieIndexerStatusRepository providerStatusRepository,
            IEventAggregator eventAggregator,
            IRuntimeInfo runtimeInfo,
            Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
        }

        public ReleaseInfo GetLastRssSyncReleaseInfo(int indexerId)
        {
            return GetProviderStatus(indexerId).LastRssSyncReleaseInfo;
        }

        public void UpdateRssSyncStatus(int indexerId, ReleaseInfo releaseInfo)
        {
            lock (_syncRoot)
            {
                var status = GetProviderStatus(indexerId);
                status.LastRssSyncReleaseInfo = releaseInfo;
                _providerStatusRepository.Upsert(status);
            }
        }
    }
}
