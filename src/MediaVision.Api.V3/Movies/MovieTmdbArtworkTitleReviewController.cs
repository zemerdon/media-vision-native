#pragma warning disable SA1117, SA1515, SA1500
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.Tmdb;
using MediaVision.Core.Movies;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace MediaVision.Api.V3.Movies
{
    public sealed class TmdbArtworkTitleReviewRow
    {
        public int MovieId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
    }

    public sealed class TmdbArtworkTitleReviewCandidate
    {
        public int TmdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string VerificationToken { get; set; }
    }

    public sealed class TmdbArtworkTitleReviewOptions
    {
        public List<TmdbArtworkTitleReviewCandidate> Candidates { get; set; } = new();
    }

    public sealed class TmdbArtworkTitleReviewConfirmRequest
    {
        public int MovieId { get; set; }
        public int TmdbId { get; set; }
        public string SearchTerm { get; set; }
        public string VerificationToken { get; set; }
        public bool Confirm { get; set; }
    }

    // Movies-only: the TMDb identity is an auxiliary artwork link, never
    // permission to change an IMDb Movie's metadata ownership or file state.
    [V3ApiController("movie/tmdb-artwork-title-review")]
    public sealed class MovieTmdbArtworkTitleReviewController : Controller
    {
        private static readonly HashSet<string> SupportedMovieTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "movie", "tvMovie", "video", "short", "tvShort", "tvSpecial"
            };

        private readonly IMovieService _movies;
        private readonly ITmdbMovieMetadataLookup _tmdb;
        private readonly IMovieImdbMetadataLookup _imdb;

        public MovieTmdbArtworkTitleReviewController(
            IMovieService movies,
            ITmdbMovieMetadataLookup tmdb,
            IMovieImdbMetadataLookup imdb)
        {
            _movies = movies;
            _tmdb = tmdb;
            _imdb = imdb;
        }

        [HttpGet]
        public List<TmdbArtworkTitleReviewRow> List()
        {
            return _movies.GetAllMovies()
                .Where(m => m.Id > 0 && m.MetadataSource == MovieMetadataSource.Imdb &&
                    m.TmdbId <= 0 && !string.IsNullOrWhiteSpace(m.ImdbId))
                .OrderBy(m => m.Title).ThenBy(m => m.Id)
                .Select(m => new TmdbArtworkTitleReviewRow
                {
                    MovieId = m.Id, Title = m.Title, Year = m.Year, ImdbId = m.ImdbId
                }).ToList();
        }

        [HttpGet("candidates")]
        public TmdbArtworkTitleReviewOptions Candidates(
            [FromQuery] int movieId, [FromQuery] string searchTerm = null)
        {
            var movie = RequireUnlinkedImdbMovie(movieId);
            var term = (searchTerm ?? movie.Title)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
            {
                throw new BadRequestException("Enter a short Movie title to search TMDb.");
            }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(movie.ImdbId);
            var imdb = _imdb.GetTitle(imdbId);
            if (imdb == null || !SupportedMovieTypes.Contains(imdb.TitleType) ||
                (imdb.StartYear > 0 && movie.Year > 0 && imdb.StartYear != movie.Year))
            {
                throw new BadRequestException(
                    "Movie IMDb identity and premiere year must be independently verified.");
            }

            var verified = new List<Movie>();
            var lookupFailed = false;

            // IMDb-ID lookup is the primary evidence; independent title
            // search is supplemental and must not erase a valid exact match
            // merely because the optional search endpoint is unavailable.
            try
            {
                var lookup = _tmdb.GetByImdbId(imdbId);
                if (lookup != null)
                {
                    verified.AddRange(FilterCandidates(new[] { lookup },
                        movie, imdbId, imdb.StartYear));
                }
            }
            catch (TmdbMetadataServiceException)
            {
                lookupFailed = true;
            }

            // Search the requested title for alternative display names;
            // every candidate still needs the exact IMDb parent + real year.
            try
            {
                var results = _tmdb.Search(term, movie.Year > 0 ? movie.Year : null, 60)
                    ?? new List<Movie>();
                verified.AddRange(FilterCandidates(results, movie, imdbId, imdb.StartYear));
            }
            catch (TmdbMetadataServiceException)
            {
                if (lookupFailed)
                {
                    // Do not report a misleading empty result while both
                    // independent TMDb lookups are unavailable.
                    throw;
                }
            }

            var candidates = verified
                .GroupBy(item => item.TmdbId)
                .Where(group => group.All(item =>
                    item.Year == group.First().Year &&
                    string.Equals(item.Title, group.First().Title,
                        StringComparison.OrdinalIgnoreCase)))
                .Select(group => group.First())
                .OrderBy(item => item.Title)
                .ThenBy(item => item.TmdbId)
                .Take(60)
                .Select(item => new TmdbArtworkTitleReviewCandidate
                {
                    TmdbId = item.TmdbId,
                    Title = item.Title,
                    Year = item.Year,
                    VerificationToken = MakeToken(movie, term, item)
                }).ToList();

            return new TmdbArtworkTitleReviewOptions { Candidates = candidates };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] TmdbArtworkTitleReviewConfirmRequest request)
        {
            if (request == null || request.MovieId <= 0 || request.TmdbId <= 0 ||
                !request.Confirm || string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                throw new BadRequestException("Explicitly confirm a verified TMDb artwork identity.");
            }

            var options = Candidates(request.MovieId, request.SearchTerm);
            if (!options.Candidates.Any(item =>
                item.TmdbId == request.TmdbId &&
                string.Equals(item.VerificationToken, request.VerificationToken,
                    StringComparison.Ordinal)))
            {
                throw new BadRequestException(
                    "TMDb artwork identity changed. Search and confirm again.");
            }

            var movie = RequireUnlinkedImdbMovie(request.MovieId);
            var duplicate = _movies.FindByTmdbId(request.TmdbId);
            if (duplicate != null && duplicate.Id != movie.Id)
            {
                throw new BadRequestException("That TMDb ID already belongs to another Movie.");
            }

            // The reverse lookup must independently verify the canonical
            // movie identity before we persist the secondary artwork link.
            var current = _tmdb.GetByTmdbId(request.TmdbId);
            if (current == null ||
                MediaVision.Core.Parser.Parser.NormalizeImdbId(current.ImdbId) !=
                    MediaVision.Core.Parser.Parser.NormalizeImdbId(movie.ImdbId) ||
                (movie.Year > 0 && current.Year != movie.Year))
            {
                throw new BadRequestException(
                    "TMDb movie identity could not be independently confirmed.");
            }

            movie.TmdbId = request.TmdbId;
            _movies.UpdateMovie(movie);
            return new
            {
                movieId = movie.Id,
                tmdbId = movie.TmdbId,
                metadataSource = "imdb",
                status = "linked"
            };
        }

        private static List<Movie> FilterCandidates(
            IEnumerable<Movie> candidates, Movie owner, string imdbId, int imdbYear)
        {
            return candidates
                .Where(candidate => candidate != null && candidate.TmdbId > 0 &&
                    !string.IsNullOrWhiteSpace(candidate.Title) &&
                    MediaVision.Core.Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId &&
                    (owner.Year <= 0 || candidate.Year == owner.Year) &&
                    (imdbYear <= 0 || candidate.Year == imdbYear))
                .ToList();
        }

        private Movie RequireUnlinkedImdbMovie(int id)
        {
            var movie = id > 0 ? _movies.GetMovie(id) : null;
            if (movie == null || movie.MetadataSource != MovieMetadataSource.Imdb ||
                movie.TmdbId > 0 ||
                MediaVision.Core.Parser.Parser.NormalizeImdbId(movie.ImdbId) == null)
            {
                throw new BadRequestException(
                    "Only IMDb-primary Movies with a valid IMDb ID and no TMDb artwork link can be matched.");
            }

            return movie;
        }

        private static string MakeToken(Movie movie, string term, Movie candidate)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                movie.Id, movie.Title, movie.Year, movie.ImdbId, movie.TmdbId,
                movie.MetadataSource, SearchTerm = term,
                CandidateId = candidate.TmdbId, CandidateTitle = candidate.Title,
                CandidateYear = candidate.Year, CandidateImdbId = candidate.ImdbId
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
