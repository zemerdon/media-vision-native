using System.Collections.Generic;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource.Tmdb
{
    public interface ITmdbMovieMetadataLookup
    {
        List<Movie> Search(string term, int? year = null, int limit = 20);
        Movie GetByImdbId(string imdbId);
        Movie GetByTmdbId(int tmdbId);
    }
}
