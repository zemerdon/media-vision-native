using System;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.ThingiProvider.Status;
using NLog;

namespace MediaVision.Core.Indexers
{
    public interface IIndexerStatusService : IProviderStatusServiceBase<IndexerStatus>
    {
        ReleaseInfo GetLastRssSyncReleaseInfo(int indexerId);
        void UpdateRssSyncStatus(int indexerId, ReleaseInfo releaseInfo);

        ReleaseInfo GetLastRssSyncReleaseInfo(IndexerDefinitionBase definition);
        void UpdateRssSyncStatus(IndexerDefinitionBase definition, ReleaseInfo releaseInfo);
        void RecordSuccess(IndexerDefinitionBase definition);
        void RecordFailure(IndexerDefinitionBase definition, TimeSpan minimumBackOff = default(TimeSpan));
        void RecordConnectionFailure(IndexerDefinitionBase definition);
    }

    public class IndexerStatusService : ProviderStatusServiceBase<IIndexer, IndexerStatus>, IIndexerStatusService
    {
        private readonly IMovieIndexerStatusService _movieIndexerStatusService;

        public IndexerStatusService(
            IIndexerStatusRepository providerStatusRepository,
            IMovieIndexerStatusService movieIndexerStatusService,
            IEventAggregator eventAggregator,
            IRuntimeInfo runtimeInfo,
            Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
            _movieIndexerStatusService = movieIndexerStatusService;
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

        public ReleaseInfo GetLastRssSyncReleaseInfo(IndexerDefinitionBase definition)
        {
            return definition is MovieIndexerDefinition
                ? _movieIndexerStatusService.GetLastRssSyncReleaseInfo(definition.Id)
                : GetLastRssSyncReleaseInfo(definition.Id);
        }

        public void UpdateRssSyncStatus(IndexerDefinitionBase definition, ReleaseInfo releaseInfo)
        {
            if (definition is MovieIndexerDefinition)
            {
                _movieIndexerStatusService.UpdateRssSyncStatus(definition.Id, releaseInfo);
                return;
            }

            UpdateRssSyncStatus(definition.Id, releaseInfo);
        }

        public void RecordSuccess(IndexerDefinitionBase definition)
        {
            if (definition is MovieIndexerDefinition)
            {
                _movieIndexerStatusService.RecordSuccess(definition.Id);
                return;
            }

            RecordSuccess(definition.Id);
        }

        public void RecordFailure(IndexerDefinitionBase definition, TimeSpan minimumBackOff = default(TimeSpan))
        {
            if (definition is MovieIndexerDefinition)
            {
                _movieIndexerStatusService.RecordFailure(definition.Id, minimumBackOff);
                return;
            }

            RecordFailure(definition.Id, minimumBackOff);
        }

        public void RecordConnectionFailure(IndexerDefinitionBase definition)
        {
            if (definition is MovieIndexerDefinition)
            {
                _movieIndexerStatusService.RecordConnectionFailure(definition.Id);
                return;
            }

            RecordConnectionFailure(definition.Id);
        }
    }
}
