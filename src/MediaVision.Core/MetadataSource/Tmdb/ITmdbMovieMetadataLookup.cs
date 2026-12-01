using System.Collections.Generic;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource.Tmdb
{
    public interface ITmdbMovieMetadataLookup
    {
        List<Movie> Search(string term, int? year = null, int limit = 20);
        List<Movie> SearchImportCandidates(string term, int? year = null, int limit = 20);

        List<Movie> SearchDatedImportCandidates(string term, int year, int limit = 20);

        Movie GetByImdbId(string imdbId);

        // Import evidence must not use the ordinary first-match fallback.
        Movie GetUniqueImportIdentityByImdbId(string imdbId) => null;
        Movie GetByTmdbId(int tmdbId);
    }
}
