using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.Tmdb;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IMovieMetadataSearchService
    {
        List<Movie> Search(string term, int? year = null, int limit = 20);

        // An independent Movies-only importer can request bounded title
        // variant rival coverage without changing ordinary search behavior.
        List<Movie> SearchForImport(string term, int? year = null, int limit = 20) =>
            Search(term, year, limit);

        // Verification-only distinct Movie provider evidence. Never replaces configured Movies
        // lookup ownership or initiates an import.
        List<Movie> SearchIndependent(string term, int? year = null, int limit = 20) =>
            new List<Movie>();
    }

    // Lookup-only metadata: does not add fields to the persisted Movie model.
    public class MovieSearchCandidate : Movie
    {
        public List<string> PreviewActors { get; set; } = new List<string>();
        public MovieMetadataSource LookupSource { get; set; }
    }

    public class MovieMetadataSearchService : IMovieMetadataSearchService
    {
        private static readonly string[] MovieTitleTypes =
        {
            "movie",
            "tvMovie",
            "video",
            "short",
            "tvShort",
            "tvSpecial"
        };

        private readonly IMovieImdbMetadataLookup _imdbLookup;
        private readonly ITmdbMovieMetadataLookup _tmdbLookup;
        private readonly Logger _logger;
        private readonly IMovieMetadataPreferencesService _preferences;

        public MovieMetadataSearchService(
            IMovieImdbMetadataLookup imdbLookup,
            ITmdbMovieMetadataLookup tmdbLookup,
            IMovieMetadataPreferencesService preferences,
            Logger logger)
        {
            _imdbLookup = imdbLookup;
            _tmdbLookup = tmdbLookup;
            _logger = logger;
            _preferences = preferences;
        }

        public List<Movie> SearchIndependent(string term, int? year = null, int limit = 20)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<Movie>();
            }

            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            if (preferences.PrimarySource == MovieMetadataSource.Tmdb)
            {
                return preferences.ImdbEnabled
                    ? _imdbLookup.SearchTitlesWithDetails(term.Trim(), year, MovieTitleTypes, limit)
                        .Where(title => title != null && title.Tconst > 0)
                        .Select(MapImdbTitle)
                        .ToList()
                    : new List<Movie>();
            }

            if (!preferences.TmdbEnabled)
            {
                return new List<Movie>();
            }

            // Independent evidence is read-only; never consult Series.
            return _tmdbLookup.Search(term.Trim(), year, limit)
                .Where(movie => movie.TmdbId > 0)
                .Select(MapTmdbIndependentVerification)
                .Cast<Movie>()
                .ToList();
        }

        public List<Movie> Search(string term, int? year = null, int limit = 20) =>
            SearchInternal(term, year, limit, false);

        public List<Movie> SearchForImport(string term, int? year = null, int limit = 20) =>
            SearchInternal(term, year, limit, true);

        private List<Movie> SearchInternal(string term, int? year, int limit, bool importMode)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<Movie>();
            }

            var trimmedTerm = term.Trim();

            // An explicitly contradictory folder year is a definitive miss,
            // not an IMDb outage. Do not fall through to a slow remote TMDB
            // request that could return the wrong remake or a network error.
            var folderYearMatch = System.Text.RegularExpressions.Regex.Match(
                trimmedTerm,
                @"^.+\s+\((?<year>(?:18|19|20)\d{2})\)$");
            if (year.HasValue &&
                folderYearMatch.Success &&
                int.TryParse(folderYearMatch.Groups["year"].Value, out var folderYear) &&
                folderYear != year.Value)
            {
                return new List<Movie>();
            }

            // Only the Movie manager's settings choose provider precedence.
            // Empty results may try the enabled secondary source as before.
            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            var order = preferences.GetLookupOrder();
            for (var index = 0; index < order.Count; index++)
            {
                var source = order[index];
                var hasFallback = index + 1 < order.Count;
                try
                {
                    List<Movie> candidates;
                    if (source == MovieMetadataSource.Imdb)
                    {
                        var imdbTitles = importMode
                            ? _imdbLookup.SearchTitlesWithDetails(trimmedTerm, year, MovieTitleTypes, limit)
                            : _imdbLookup.SearchTitles(trimmedTerm, year, MovieTitleTypes, limit);

                        candidates = imdbTitles.Select(MapImdbTitle).Cast<Movie>().ToList();
                    }
                    else
                    {
                        candidates = _tmdbLookup.Search(trimmedTerm, year, limit)
                            .Where(movie => movie.TmdbId > 0)
                            .Select(MapTmdbTitle)
                            .Cast<Movie>()
                            .ToList();
                    }

                    if (candidates.Count > 0 || !hasFallback)
                    {
                        return candidates;
                    }
                }
                catch (ImdbMetadataServiceException ex) when (
                    source == MovieMetadataSource.Imdb &&
                    hasFallback &&
                    !importMode)
                {
                    _logger.Warn(ex, "Private IMDb Movie title lookup unavailable; attempting enabled TMDB fallback");
                }
                catch (TmdbMetadataServiceException) when (
                    source == MovieMetadataSource.Tmdb &&
                    hasFallback &&
                    !importMode)
                {
                    _logger.Debug("Movie TMDB title service unavailable; attempting enabled IMDb fallback");
                }
            }

            return new List<Movie>();
        }

        // Independent verification is explicitly IMDb-only and read-only.
        // Ordinary TMDb search results instead remain TMDb-owned.
        private static MovieSearchCandidate MapTmdbIndependentVerification(Movie candidate)
        {
            var verified = MapTmdbTitle(candidate);
            verified.MetadataSource = string.IsNullOrWhiteSpace(verified.ImdbId)
                ? MovieMetadataSource.Tmdb
                : MovieMetadataSource.Imdb;
            return verified;
        }

        private static MovieSearchCandidate MapTmdbTitle(Movie candidate)
        {
            return new MovieSearchCandidate
            {
                LookupSource = MovieMetadataSource.Tmdb,
                MetadataSource = MovieMetadataSource.Tmdb,
                ImdbId = Parser.Parser.NormalizeImdbId(candidate.ImdbId),
                TmdbId = candidate.TmdbId,
                Title = candidate.Title,
                OriginalTitle = candidate.OriginalTitle,
                AlternateTitles = candidate.AlternateTitles,
                CleanTitle = candidate.CleanTitle,
                SortTitle = candidate.SortTitle,
                Year = candidate.Year,
                Runtime = candidate.Runtime,
                Overview = candidate.Overview,
                Studio = candidate.Studio,
                OriginalLanguage = candidate.OriginalLanguage,
                Genres = candidate.Genres,
                Images = candidate.Images,
                Keywords = candidate.Keywords,
                InCinemas = candidate.InCinemas,
                PhysicalRelease = candidate.PhysicalRelease,
                DigitalRelease = candidate.DigitalRelease
            };
        }

        private static Movie MapImdbTitle(ImdbTitleEntry title)
        {
            return new MovieSearchCandidate
            {
                LookupSource = MovieMetadataSource.Imdb,
                PreviewActors = title.Actors ?? new List<string>(),
                ImdbRating = title.Rating,
                ImdbId = ImdbTsvReader.FormatTconst(title.Tconst),
                MetadataSource = MovieMetadataSource.Imdb,
                Title = title.PrimaryTitle,
                OriginalTitle = title.OriginalTitle,
                CleanTitle = title.PrimaryTitle?.CleanMovieTitle(),
                SortTitle = title.PrimaryTitle,
                Year = title.StartYear,
                Runtime = title.RuntimeMinutes,
                Genres = title.Genres ?? new List<string>()
            };
        }

        private static Movie PromoteToImdbOwned(Movie movie)
        {
            movie.ImdbId = Parser.Parser.NormalizeImdbId(movie.ImdbId);
            movie.MetadataSource = MovieMetadataSource.Imdb;
            return movie;
        }
    }
}
