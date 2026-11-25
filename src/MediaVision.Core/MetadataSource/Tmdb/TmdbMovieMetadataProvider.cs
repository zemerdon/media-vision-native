using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource.Tmdb
{
    // TMDb owns Movies identified by the canonical Radarr/TMDb ID.
    // IMDb remains an optional external identifier, not an ownership veto.
    public sealed class TmdbMovieMetadataProvider : IMovieMetadataProvider
    {
        private readonly ITmdbMovieMetadataLookup _lookup;

        public TmdbMovieMetadataProvider(ITmdbMovieMetadataLookup lookup)
        {
            _lookup = lookup;
        }

        public MovieMetadataSource Source => MovieMetadataSource.Tmdb;

        public Movie GetMovieInfo(Movie movie)
        {
            if (movie == null || movie.TmdbId <= 0)
            {
                throw new MovieNotFoundException(
                    "A valid TMDb Movie ID is required for TMDb ownership.");
            }

            var fetched = _lookup.GetByTmdbId(movie.TmdbId);
            if (fetched == null || fetched.TmdbId != movie.TmdbId)
            {
                // Protect imported Radarr IDs: never silently switch to a
                // different Movie based on title/year or an IMDb match.
                throw new MovieNotFoundException(
                    $"TMDb Movie {movie.TmdbId} could not be verified.");
            }

            fetched.MetadataSource = MovieMetadataSource.Tmdb;
            fetched.TmdbId = movie.TmdbId;

            // Preserve a known imported secondary IMDb ID even if the
            // TMDb response lacks it. Never promote IMDb to ownership.
            if (!string.IsNullOrWhiteSpace(movie.ImdbId))
            {
                fetched.ImdbId = movie.ImdbId;
            }

            return fetched;
        }
    }
}
