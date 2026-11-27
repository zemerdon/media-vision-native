#pragma warning disable SA1117, SA1515, SA1500
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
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
    public sealed class MovieImdbTitleReviewRow
    {
        public int MovieId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public int TmdbId { get; set; }
        public string ImdbId { get; set; }
        public string MetadataSource { get; set; }
    }

    public sealed class MovieImdbTitleReviewCandidate
    {
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string VerificationToken { get; set; }
        public string Evidence { get; set; }
    }

    public sealed class MovieImdbTitleReviewOptions
    {
        public List<MovieImdbTitleReviewCandidate> Candidates { get; set; } = new();
    }

    public sealed class MovieImdbTitleReviewConfirmRequest
    {
        public int MovieId { get; set; }
        public string ImdbId { get; set; }
        public string VerificationToken { get; set; }
        public string SearchTerm { get; set; }
        public bool Confirm { get; set; }
    }

    // Movies-only manual verification of optional secondary IMDb identity.
    // This is never a Movie metadata-source conversion or a Fix Match action.
    // A TMDb-verified crosswalk takes precedence. Where TMDb omits IMDb,
    // offer a separate title-and-year review (like Series): never auto-link
    // those suggestions, require explicit confirmation and a current
    // IMDb detail check. Metadata ownership remains TMDb.
    [V3ApiController("movie/imdb-title-review")]
    public sealed class MovieImdbTitleReviewController : Controller
    {
        private static readonly HashSet<string> SupportedMovieTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "movie", "tvMovie", "video", "short", "tvShort", "tvSpecial"
            };

        private readonly IMovieService _movies;
        private readonly IMovieRepository _repository;
        private readonly ITmdbMovieMetadataLookup _tmdb;
        private readonly IMovieImdbMetadataLookup _imdb;

        public MovieImdbTitleReviewController(
            IMovieService movies,
            IMovieRepository repository,
            ITmdbMovieMetadataLookup tmdb,
            IMovieImdbMetadataLookup imdb)
        {
            _movies = movies;
            _repository = repository;
            _tmdb = tmdb;
            _imdb = imdb;
        }

        [HttpGet]
        public List<MovieImdbTitleReviewRow> List()
        {
            return _movies.GetAllMovies()
                .Where(movie => movie.Id > 0 &&
                    movie.MetadataSource == MovieMetadataSource.Tmdb &&
                    movie.TmdbId > 0)
                .OrderBy(movie => movie.Title)
                .ThenBy(movie => movie.Id)
                .Select(movie => new MovieImdbTitleReviewRow
                {
                    MovieId = movie.Id,
                    Title = movie.Title,
                    Year = movie.Year,
                    TmdbId = movie.TmdbId,
                    ImdbId = movie.ImdbId,
                    MetadataSource = "tmdb"
                }).ToList();
        }

        [HttpGet("candidates")]
        public MovieImdbTitleReviewOptions Candidates(
            [FromQuery] int movieId, [FromQuery] string searchTerm = null)
        {
            var owner = RequireUnlinkedTmdbMovie(movieId);
            var term = (searchTerm ?? owner.Title)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
            {
                throw new BadRequestException("Enter a short Movie title to search IMDb.");
            }

            // The exact saved TMDb identity and year must remain valid,
            // regardless of whether TMDb also supplies an IMDb crosswalk.
            var tmdb = _tmdb.GetByTmdbId(owner.TmdbId);
            if (tmdb == null || tmdb.TmdbId != owner.TmdbId ||
                tmdb.Year <= 0 || tmdb.Year != owner.Year ||
                FolderYearContradicts(owner))
            {
                return new MovieImdbTitleReviewOptions();
            }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(tmdb.ImdbId);
            if (!string.IsNullOrWhiteSpace(tmdb.ImdbId) && imdbId == null)
            {
                // Bad source identity is not permission to search blindly.
                return new MovieImdbTitleReviewOptions();
            }

            if (imdbId != null)
            {
                var title = _imdb.GetTitle(imdbId);
                if (!ValidTitle(title, imdbId, owner.Year))
                {
                    return new MovieImdbTitleReviewOptions();
                }

                var display = DisplayTitle(title);
                return new MovieImdbTitleReviewOptions
                {
                    Candidates = new List<MovieImdbTitleReviewCandidate>
                    {
                        MakeCandidate(owner, tmdb, term, imdbId, display,
                            title.StartYear, title.TitleType, "tmdb-crosswalk")
                    }
                };
            }

            // Same operator-assisted search pattern as Series, but remain
            // Movies-owned and fail closed on unsupported types, uncertain
            // years, duplicate IMDb identities and differing titles.
            var entries = _imdb.SearchTitles(term, owner.Year,
                SupportedMovieTypes.ToArray(), 30) ?? new List<ImdbTitleEntry>();
            var candidates = entries
                .Where(entry => entry != null && entry.Tconst > 0 &&
                    SupportedMovieTypes.Contains(entry.TitleType) &&
                    entry.StartYear == owner.Year &&
                    !string.IsNullOrWhiteSpace(DisplayTitle(entry)))
                .GroupBy(entry => entry.Tconst)
                .Where(group => group.All(item =>
                    item.StartYear == group.First().StartYear &&
                    string.Equals(item.TitleType, group.First().TitleType,
                        StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(DisplayTitle(item), DisplayTitle(group.First()),
                        StringComparison.OrdinalIgnoreCase)))
                .Select(group => group.First())
                .Where(entry => MatchingStoredTitle(owner, entry))
                .Select(entry => MakeCandidate(owner, tmdb, term,
                    ImdbTsvReader.FormatTconst(entry.Tconst),
                    DisplayTitle(entry), entry.StartYear, entry.TitleType,
                    "title-year-review"))
                .Take(30)
                .ToList();

            return new MovieImdbTitleReviewOptions { Candidates = candidates };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] MovieImdbTitleReviewConfirmRequest request)
        {
            if (request == null || request.MovieId <= 0 || !request.Confirm ||
                string.IsNullOrWhiteSpace(request.ImdbId) ||
                string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                throw new BadRequestException(
                    "Explicitly confirm an independently verified Movie IMDb identity.");
            }

            // Re-query BOTH independently configured Movie providers. The
            // selected option and its snapshot token must still be current.
            var options = Candidates(request.MovieId, request.SearchTerm);
            var selected = options.Candidates.SingleOrDefault(candidate =>
                string.Equals(candidate.ImdbId, request.ImdbId,
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(candidate.VerificationToken,
                    request.VerificationToken, StringComparison.Ordinal));
            if (selected == null)
            {
                throw new BadRequestException(
                    "IMDb and TMDb evidence changed. Verify the Movie again.");
            }

            var owner = RequireUnlinkedTmdbMovie(request.MovieId);
            var liveTitle = _imdb.GetTitle(selected.ImdbId);
            if (!ValidTitle(liveTitle, selected.ImdbId, owner.Year) ||
                !string.Equals(DisplayTitle(liveTitle), selected.Title,
                    StringComparison.Ordinal) ||
                (selected.Evidence == "title-year-review" &&
                 !MatchingStoredTitle(owner, liveTitle)))
            {
                throw new BadRequestException(
                    "IMDb title evidence changed or contradicts the saved Movie.");
            }

            if (_movies.GetAllMovies().Any(movie =>
                movie.Id != owner.Id &&
                string.Equals(
                    MediaVision.Core.Parser.Parser.NormalizeImdbId(movie.ImdbId),
                    selected.ImdbId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new BadRequestException(
                    "That IMDb identity already belongs to another Movie.");
            }

            // CAS only the secondary IMDb ID, guarding all operational
            // fields and the saved canonical TMDb owner against concurrent
            // edits. Do not call UpdateMovie (which runs auto-tagging).
            if (!_repository.TryLinkImdbIdentity(owner, selected.ImdbId))
            {
                throw new BadRequestException(
                    "Movie identity or settings changed. Reload and verify again.");
            }

            return new
            {
                movieId = owner.Id,
                imdbId = selected.ImdbId,
                metadataSource = "tmdb",
                status = "linked"
            };
        }

        private Movie RequireUnlinkedTmdbMovie(int id)
        {
            var movie = id > 0 ? _movies.GetMovie(id) : null;
            if (movie == null || movie.MetadataSource != MovieMetadataSource.Tmdb ||
                movie.TmdbId <= 0 || !string.IsNullOrWhiteSpace(movie.ImdbId) ||
                string.IsNullOrWhiteSpace(movie.Title) || movie.Year <= 0)
            {
                throw new BadRequestException(
                    "Select a TMDb-primary Movie with a known TMDb ID, title and year, and no saved IMDb ID.");
            }

            return movie;
        }

        private static string DisplayTitle(ImdbTitleEntry entry)
        {
            return !string.IsNullOrWhiteSpace(entry?.PrimaryTitle)
                ? entry.PrimaryTitle : entry?.OriginalTitle;
        }

        private static bool ValidTitle(ImdbTitleEntry title, string imdbId, int year)
        {
            return title != null && title.Tconst > 0 &&
                SupportedMovieTypes.Contains(title.TitleType) &&
                string.Equals(ImdbTsvReader.FormatTconst(title.Tconst), imdbId,
                    StringComparison.OrdinalIgnoreCase) &&
                title.StartYear > 0 && title.StartYear == year &&
                !string.IsNullOrWhiteSpace(DisplayTitle(title));
        }

        private static string NormalizeTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return string.Empty;
            }

            return new string(title.Normalize(NormalizationForm.FormD)
                    .Where(char.IsLetterOrDigit).ToArray())
                .ToLowerInvariant();
        }

        private static bool MatchingStoredTitle(Movie owner, ImdbTitleEntry entry)
        {
            var candidates = new[] { owner.Title, owner.OriginalTitle };
            var names = new[] { entry.PrimaryTitle, entry.OriginalTitle };
            return candidates.Any(saved => !string.IsNullOrWhiteSpace(saved) &&
                names.Any(name => NormalizeTitle(saved) == NormalizeTitle(name)));
        }

        private static bool FolderYearContradicts(Movie owner)
        {
            var folder = Path.GetFileName(
                owner.Path?.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) ?? string.Empty);
            var match = Regex.Match(folder, @"\((?<year>(?:18|19|20)\d{2})\)$");
            return match.Success &&
                int.TryParse(match.Groups["year"].Value, out var year) &&
                owner.Year != year;
        }

        private static MovieImdbTitleReviewCandidate MakeCandidate(
            Movie owner, Movie tmdb, string term, string imdbId,
            string title, int year, string titleType, string evidence)
        {
            return new MovieImdbTitleReviewCandidate
            {
                ImdbId = imdbId, Title = title, Year = year,
                Evidence = evidence,
                VerificationToken = MakeToken(owner, tmdb, term, imdbId,
                    title, year, titleType, evidence)
            };
        }

        private static string MakeToken(Movie owner, Movie tmdb, string term,
            string imdbId, string title, int year, string titleType,
            string evidence)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                owner.Id, owner.Title, owner.OriginalTitle, owner.Year,
                owner.TmdbId, owner.ImdbId, owner.MetadataSource, owner.Path,
                owner.Monitored, owner.QualityProfileId,
                RemoteTmdbId = tmdb.TmdbId, RemoteTmdbYear = tmdb.Year,
                RemoteTmdbImdb = tmdb.ImdbId,
                SearchTerm = term, Evidence = evidence,
                CandidateId = imdbId, CandidateTitle = title,
                CandidateYear = year, CandidateType = titleType
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
