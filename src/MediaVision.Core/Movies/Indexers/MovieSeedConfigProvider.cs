using System;
using MediaVision.Core.Download.Clients;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieSeedConfigProvider
    {
        TorrentSeedConfiguration GetSeedConfiguration(int indexerId);
    }

    public class MovieSeedConfigProvider : IMovieSeedConfigProvider
    {
        private readonly IMovieCachedIndexerSettingsProvider _cachedIndexerSettingsProvider;

        public MovieSeedConfigProvider(IMovieCachedIndexerSettingsProvider cachedIndexerSettingsProvider)
        {
            _cachedIndexerSettingsProvider = cachedIndexerSettingsProvider;
        }

        public TorrentSeedConfiguration GetSeedConfiguration(int indexerId)
        {
            if (indexerId == 0)
            {
                return null;
            }

            var seedCriteria = _cachedIndexerSettingsProvider.GetSettings(indexerId)?.SeedCriteriaSettings;
            if (seedCriteria == null)
            {
                return null;
            }

            var result = new TorrentSeedConfiguration
            {
                Ratio = seedCriteria.SeedRatio
            };

            if (seedCriteria.SeedTime.HasValue)
            {
                result.SeedTime = TimeSpan.FromMinutes(seedCriteria.SeedTime.Value);
            }

            return result;
        }
    }
}
