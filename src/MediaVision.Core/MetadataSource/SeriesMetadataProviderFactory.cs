using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    public interface ISeriesMetadataProviderFactory
    {
        ISeriesMetadataProvider GetProvider(Series series);
        ISeriesMetadataProvider GetProvider(SeriesMetadataSource source);
    }

    public class SeriesMetadataProviderFactory : ISeriesMetadataProviderFactory
    {
        private readonly Dictionary<SeriesMetadataSource, ISeriesMetadataProvider> _providers;

        public SeriesMetadataProviderFactory(IEnumerable<ISeriesMetadataProvider> providers)
        {
            _providers = providers.ToDictionary(provider => provider.Source);
        }

        public ISeriesMetadataProvider GetProvider(Series series)
        {
            return GetProvider(series.MetadataSource);
        }

        public ISeriesMetadataProvider GetProvider(SeriesMetadataSource source)
        {
            if (_providers.TryGetValue(source, out var provider))
            {
                return provider;
            }

            // Never silently fall back to TVDB for a series owned by another provider.
            // A missing provider is an availability/configuration error, not permission
            // to change the series' metadata authority.
            throw new SeriesMetadataProviderNotFoundException(source);
        }
    }
}
