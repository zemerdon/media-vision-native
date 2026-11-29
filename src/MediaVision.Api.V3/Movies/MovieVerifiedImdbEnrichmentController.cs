#pragma warning disable SA1117, SA1500, SA1501, SA1503, SA1515, SA1519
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
    public sealed class MovieVerifiedImdbCandidate
    {
        public int MovieId { get; set; }
        public int TmdbId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string Token { get; set; }
    }

    public sealed class MovieVerifiedImdbPreview
    {
        public int Eligible { get; set; }
        public int Unresolved { get; set; }
        public List<MovieVerifiedImdbCandidate> Candidates { get; set; } = new();
    }

    public sealed class MovieVerifiedImdbApplyRequest
    {
        public bool Confirm { get; set; }
        public List<MovieVerifiedImdbCandidate> Candidates { get; set; } = new();
    }

    // Movie settings and provider selection NEVER depend on Series.
    // Only TMDb's exact saved Movie ID may introduce an IMDb candidate.
    [V3ApiController("movie/imdb-auto-enrichment")]
    public sealed class MovieVerifiedImdbEnrichmentController : Controller
    {
        private static readonly HashSet<string> FilmTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "movie", "tvMovie", "video", "short", "tvShort", "tvSpecial"
            };

        private readonly IMovieService _movies;
        private readonly IMovieRepository _repository;
        private readonly ITmdbMovieMetadataLookup _tmdb;
        private readonly IMovieImdbMetadataLookup _imdb;

        public MovieVerifiedImdbEnrichmentController(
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

        [HttpGet("preview")]
        public MovieVerifiedImdbPreview Preview()
        {
            var owners = _movies.GetAllMovies()
                .Where(movie => movie.Id > 0 && movie.TmdbId > 0 &&
                    movie.MetadataSource == MovieMetadataSource.Tmdb &&
                    string.IsNullOrWhiteSpace(movie.ImdbId))
                .OrderBy(movie => movie.Id).ToList();

            var preview = new MovieVerifiedImdbPreview { Eligible = owners.Count };
            foreach (var owner in owners.Take(100))
            {
                var candidate = Verify(owner);
                if (candidate == null) preview.Unresolved++;
                else preview.Candidates.Add(candidate);
            }

            preview.Unresolved += Math.Max(0, owners.Count - 100);
            return preview;
        }

        [HttpPost("apply")]
        public object Apply([FromBody] MovieVerifiedImdbApplyRequest request)
        {
            if (request == null || !request.Confirm ||
                request.Candidates == null || request.Candidates.Count is < 1 or > 100 ||
                request.Candidates.Select(candidate => candidate.MovieId).Distinct().Count() !=
                    request.Candidates.Count)
            {
                throw new BadRequestException("Review unique, verified Movie IDs and explicitly confirm.");
            }

            var linked = 0;
            var rejected = 0;
            foreach (var expected in request.Candidates)
            {
                var owner = _movies.GetMovie(expected.MovieId);
                var verified = Verify(owner);
                if (verified == null || expected.TmdbId != verified.TmdbId ||
                    !string.Equals(expected.ImdbId, verified.ImdbId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(expected.Token, verified.Token, StringComparison.Ordinal) ||
                    !_repository.TryLinkImdbIdentity(owner, verified.ImdbId))
                {
                    rejected++;
                }
                else
                {
                    linked++;
                }
            }

            return new { linked, rejected };
        }

        private MovieVerifiedImdbCandidate Verify(Movie owner)
        {
            if (owner == null || owner.Id <= 0 || owner.TmdbId <= 0 ||
                owner.Year <= 0 || owner.MetadataSource != MovieMetadataSource.Tmdb ||
                !string.IsNullOrWhiteSpace(owner.ImdbId) || FolderYearContradicts(owner))
            {
                return null;
            }

            Movie remote;
            try { remote = _tmdb.GetByTmdbId(owner.TmdbId); }
            catch (Exception) { return null; }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(remote?.ImdbId);
            if (remote == null || remote.TmdbId != owner.TmdbId ||
                remote.Year != owner.Year || imdbId == null)
            {
                return null;
            }

            ImdbTitleEntry imdb;
            try { imdb = _imdb.GetTitle(imdbId); }
            catch (Exception) { return null; }

            var title = !string.IsNullOrWhiteSpace(imdb?.PrimaryTitle) ?
                imdb.PrimaryTitle : imdb?.OriginalTitle;
            var originalName = !string.IsNullOrWhiteSpace(imdb?.OriginalTitle) ?
                imdb.OriginalTitle : imdb?.PrimaryTitle;
            if (imdb == null || imdb.Tconst <= 0 ||
                ImdbTsvReader.FormatTconst(imdb.Tconst) != imdbId ||
                !FilmTypes.Contains(imdb.TitleType) || imdb.StartYear != owner.Year ||
                !(ExactTitle(owner.Title, title) ||
                  ExactTitle(owner.OriginalTitle, title) ||
                  ExactTitle(owner.Title, originalName) ||
                  ExactTitle(owner.OriginalTitle, originalName)) ||
                _movies.GetAllMovies().Any(item => item.Id != owner.Id &&
                    string.Equals(item.ImdbId, imdbId, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            var snapshot = JsonConvert.SerializeObject(new
            {
                owner.Id, owner.TmdbId, owner.Title, owner.OriginalTitle,
                owner.Year, owner.Path, owner.Monitored, owner.QualityProfileId,
                owner.MetadataSource, RemoteImdbId = remote.ImdbId, RemoteTmdbId = remote.TmdbId, RemoteYear = remote.Year,
                ImdbId = imdbId, ImdbTitle = title, imdb.StartYear, imdb.TitleType
            });

            return new MovieVerifiedImdbCandidate
            {
                MovieId = owner.Id, TmdbId = owner.TmdbId,
                ImdbId = imdbId, Title = title, Year = owner.Year,
                Token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)))
            };
        }

        private static bool ExactTitle(string left, string right) =>
            !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right) &&
            new string(left.Normalize(NormalizationForm.FormD)
                .Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant() ==
            new string(right.Normalize(NormalizationForm.FormD)
                .Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        private static bool FolderYearContradicts(Movie owner)
        {
            var folder = Path.GetFileName(
                owner.Path?.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) ?? string.Empty);
            var match = Regex.Match(folder, @"\((?<year>(?:18|19|20)\d{2})\)$");
            return match.Success &&
                int.TryParse(match.Groups["year"].Value, out var year) &&
                year != owner.Year;
        }
    }
}
