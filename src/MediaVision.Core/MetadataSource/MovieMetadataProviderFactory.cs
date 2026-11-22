using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource
{
    public interface IMovieMetadataProviderFactory
    {
        IMovieMetadataProvider GetProvider(Movie movie);
        IMovieMetadataProvider GetProvider(MovieMetadataSource source);
    }

    public class MovieMetadataProviderFactory : IMovieMetadataProviderFactory
    {
        private readonly Dictionary<MovieMetadataSource, IMovieMetadataProvider> _providers;

        public MovieMetadataProviderFactory(IEnumerable<IMovieMetadataProvider> providers)
        {
            _providers = providers.ToDictionary(provider => provider.Source);
        }

        public IMovieMetadataProvider GetProvider(Movie movie)
        {
            return GetProvider(movie.MetadataSource);
        }

        public IMovieMetadataProvider GetProvider(MovieMetadataSource source)
        {
            if (_providers.TryGetValue(source, out var provider))
            {
                return provider;
            }

            throw new MovieMetadataProviderNotFoundException(source);
        }
    }
}
