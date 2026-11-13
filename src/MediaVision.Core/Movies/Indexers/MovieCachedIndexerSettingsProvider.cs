using System;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieCachedIndexerSettingsProvider
    {
        CachedIndexerSettings GetSettings(int indexerId);
    }

    public class MovieCachedIndexerSettingsProvider :
        IMovieCachedIndexerSettingsProvider,
        IHandle<ProviderUpdatedEvent<IMovieIndexer>>,
        IHandle<ProviderDeletedEvent<IMovieIndexer>>
    {
        private readonly IMovieIndexerFactory _indexerFactory;
        private readonly ICached<CachedIndexerSettings> _cache;

        public MovieCachedIndexerSettingsProvider(IMovieIndexerFactory indexerFactory, ICacheManager cacheManager)
        {
            _indexerFactory = indexerFactory;
            _cache = cacheManager.GetRollingCache<CachedIndexerSettings>(GetType(), "settingsByMovieIndexer", TimeSpan.FromHours(1));
        }

        public CachedIndexerSettings GetSettings(int indexerId)
        {
            if (indexerId == 0)
            {
                return null;
            }

            return _cache.Get(indexerId.ToString(), () => FetchIndexerSettings(indexerId));
        }

        private CachedIndexerSettings FetchIndexerSettings(int indexerId)
        {
            var indexer = _indexerFactory.Find(indexerId);

            if (indexer?.Settings is not IIndexerSettings indexerSettings)
            {
                return null;
            }

            var settings = new CachedIndexerSettings
            {
                FailDownloads = indexerSettings.FailDownloads.Select(value => (FailDownloads)value).ToHashSet()
            };

            if (indexer.Settings is ITorrentIndexerSettings torrentSettings)
            {
                settings.SeedCriteriaSettings = torrentSettings.SeedCriteria;
            }

            return settings;
        }

        public void Handle(ProviderUpdatedEvent<IMovieIndexer> message)
        {
            _cache.Clear();
        }

        public void Handle(ProviderDeletedEvent<IMovieIndexer> message)
        {
            _cache.Clear();
        }
    }
}
