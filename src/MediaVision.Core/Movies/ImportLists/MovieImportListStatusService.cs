using System;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;
using NLog;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListStatusService :
        IProviderStatusServiceBase<MovieImportListStatus>
    {
        MovieImportListStatus GetListStatus(int importListId);
        void UpdateListSyncStatus(int importListId, bool removedItems);
    }

    public class MovieImportListStatusService :
        ProviderStatusServiceBase<IMovieImportList, MovieImportListStatus>,
        IMovieImportListStatusService
    {
        public MovieImportListStatusService(
            IMovieImportListStatusRepository providerStatusRepository,
            IEventAggregator eventAggregator,
            IRuntimeInfo runtimeInfo,
            Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
        }

        public MovieImportListStatus GetListStatus(int importListId)
        {
            return GetProviderStatus(importListId);
        }

        public void UpdateListSyncStatus(int importListId, bool removedItems)
        {
            lock (_syncRoot)
            {
                var status = GetProviderStatus(importListId);
                status.LastInfoSync = DateTime.UtcNow;
                status.HasRemovedItemSinceLastSync |= removedItems;
                _providerStatusRepository.Upsert(status);
            }
        }
    }
}
