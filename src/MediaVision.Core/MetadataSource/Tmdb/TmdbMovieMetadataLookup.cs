using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using MediaVision.Common.Http;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Movies;
using MediaVision.Core.Parser;
using Newtonsoft.Json;

namespace MediaVision.Core.MetadataSource.Tmdb
{
    public class TmdbMovieMetadataLookup : ITmdbMovieMetadataLookup
    {
        private const string CompatibilityMetadataBaseUrl = "https://api.radarr.video";

        private readonly IHttpClient _httpClient;

        public TmdbMovieMetadataLookup(IHttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public List<Movie> Search(string term, int? year = null, int limit = 20) =>
            SearchCore(term, year, limit, false);

        public List<Movie> SearchImportCandidates(string term, int? year = null, int limit = 20) =>
            SearchCore(term, year, limit, true);

        private List<Movie> SearchCore(string term, int? year, int limit, bool importMode)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<Movie>();
            }

            try
            {
                var response = Get($"v1/search?q={Uri.EscapeDataString(term.Trim())}" +
                    (year.HasValue ? $"&year={year.Value}" : string.Empty));
                EnsureSuccess(response, term);

                var resources = JsonConvert.DeserializeObject<List<TmdbMovieResource>>(response.Content);
                if (importMode && !year.HasValue)
                {
                    // A malformed raw row is incomplete evidence, not a
                    // missing candidate that can safely shrink a capped page.
                    return resources?.Take(Math.Max(1, limit)).Select(MapMovie).ToList();
                }

                resources ??= new List<TmdbMovieResource>();
                var matched = resources
                    .Where(resource => resource != null && (!year.HasValue || resource.Year == year.Value))
                    .Select(MapMovie)
                    .Where(movie => movie != null)
                    .Take(Math.Max(1, limit))
                    .ToList();

                // The provider year parameter is not a strict year filter.
                // Keep exact-name adjacent-date or undated candidates for
                // import verification; ordinary searches stay year-filtered.
                // No date is altered and no alternative is auto-selected here.
                if (importMode && year.HasValue)
                {
                    var key = MovieMetadataSearchService.ExactTitleKey(term);
                    if (key.Length > 0)
                    {
                        var seen = new HashSet<int>(matched.Select(movie => movie.TmdbId));
                        var additional = resources
                            .Where(resource => resource != null && resource.Year != year.Value &&
                                (resource.Year < 1800 || Math.Abs(resource.Year - year.Value) <= 2))
                            .Select(MapMovie)
                            .Where(movie => movie != null && movie.TmdbId > 0 &&
                                MovieMetadataSearchService.Names(movie).Any(name =>
                                    MovieMetadataSearchService.ExactTitleKey(name) == key))
                            .Where(movie => seen.Add(movie.TmdbId))
                            .Take(Math.Max(1, limit));
                        matched.AddRange(additional);
                    }
                }

                return matched;
            }
            catch (Exception ex) when (ex is not TmdbMetadataServiceException)
            {
                throw new TmdbMetadataServiceException($"Unable to search TMDB Movie metadata for {term}", ex);
            }
        }

        // Retain the actual provider page, including other dates, for the
        // standalone import preview. The caller checks its cap and identities.
        public List<Movie> SearchDatedImportCandidates(string term, int year, int limit = 20)
        {
            try
            {
                var response = Get($"v1/search?q={Uri.EscapeDataString(term.Trim())}&year={year}");
                EnsureSuccess(response, term);
                var resources = JsonConvert.DeserializeObject<List<TmdbMovieResource>>(response.Content);
                return resources?.Take(Math.Max(1, limit)).Select(MapMovie).ToList();
            }
            catch (Exception ex) when (ex is not TmdbMetadataServiceException)
            {
                throw new TmdbMetadataServiceException($"Unable to search dated TMDB Movie metadata for {term}", ex);
            }
        }

        public Movie GetByImdbId(string imdbId)
        {
            var normalized = Parser.Parser.NormalizeImdbId(imdbId);
            if (normalized == null)
            {
                return null;
            }

            try
            {
                var response = Get($"v1/movie/imdb/{normalized}");
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, normalized);

                var resources = JsonConvert.DeserializeObject<List<TmdbMovieResource>>(response.Content) ??
                                new List<TmdbMovieResource>();

                var movie = resources
                    .Select(MapMovie)
                    .FirstOrDefault(candidate =>
                        candidate != null &&
                        Parser.Parser.NormalizeImdbId(candidate.ImdbId) == normalized)
                    ?? resources.Select(MapMovie).FirstOrDefault(candidate => candidate != null);

                if (movie != null && Parser.Parser.NormalizeImdbId(movie.ImdbId) != normalized)
                {
                    return null;
                }

                return movie;
            }
            catch (Exception ex) when (ex is not TmdbMetadataServiceException)
            {
                throw new TmdbMetadataServiceException($"Unable to retrieve TMDB Movie metadata for IMDb {normalized}", ex);
            }
        }

        public Movie GetUniqueImportIdentityByImdbId(string imdbId)
        {
            var normalized = Parser.Parser.NormalizeImdbId(imdbId);
            if (normalized == null)
            {
                return null;
            }

            try
            {
                var response = Get($"v1/movie/imdb/{normalized}");
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, normalized);
                var resources = JsonConvert.DeserializeObject<List<TmdbMovieResource>>(response.Content);
                if (resources?.Count != 1)
                {
                    return null;
                }

                var movie = MapMovie(resources[0]);
                return movie != null && movie.TmdbId > 0 &&
                       Parser.Parser.NormalizeImdbId(movie.ImdbId) == normalized ? movie : null;
            }
            catch (Exception ex) when (ex is not TmdbMetadataServiceException)
            {
                throw new TmdbMetadataServiceException("Unable to verify unique TMDB Movie import identity", ex);
            }
        }

        public Movie GetByTmdbId(int tmdbId)
        {
            if (tmdbId <= 0)
            {
                return null;
            }

            try
            {
                var response = Get($"v1/movie/{tmdbId}");
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, tmdbId.ToString());

                var resource = JsonConvert.DeserializeObject<TmdbMovieResource>(response.Content);
                return resource == null ? null : MapMovie(resource);
            }
            catch (Exception ex) when (ex is not TmdbMetadataServiceException)
            {
                throw new TmdbMetadataServiceException($"Unable to retrieve TMDB Movie metadata for TMDB {tmdbId}", ex);
            }
        }

        private HttpResponse Get(string resource)
        {
            var request = new HttpRequestBuilder(CompatibilityMetadataBaseUrl)
                .Resource(resource)
                .Accept(HttpAccept.Json)
                .Build();

            request.AllowAutoRedirect = true;
            request.SuppressHttpError = true;
            request.LogResponseContent = false;

            return _httpClient.Get(request);
        }

        private static void EnsureSuccess(HttpResponse response, string identity)
        {
            if (!response.HasHttpError)
            {
                return;
            }

            throw new TmdbMetadataServiceException(
                $"TMDB Movie metadata service returned HTTP {(int)response.StatusCode} for {identity}");
        }

        private static Movie MapMovie(TmdbMovieResource resource)
        {
            if (resource == null || string.IsNullOrWhiteSpace(resource.Title))
            {
                return null;
            }

            var imdbId = Parser.Parser.NormalizeImdbId(resource.ImdbId);

            var movie = new MovieSearchCandidate
            {
                LookupSource = MovieMetadataSource.Tmdb,
                ImdbId = imdbId,
                TmdbId = resource.TmdbId,
                MetadataSource = imdbId == null ? MovieMetadataSource.Tmdb : MovieMetadataSource.Imdb,
                Title = resource.Title,
                OriginalTitle = resource.OriginalTitle,

                // Translations are actual provider names, not generated aliases.
                // Use the existing alias representation; keep source/language.
                AlternateTitles = (resource.AlternativeTitles ?? new List<TmdbAlternateTitleResource>())
                    .Concat((resource.Translations ?? new List<TmdbAlternateTitleResource>())
                        .Where(title => title != null)
                        .Select(title => new TmdbAlternateTitleResource { Title = title.Title, Language = title.Language, Type = "translation" }))
                    .Where(title => title != null && !string.IsNullOrWhiteSpace(title.Title) && !title.Title.Any(char.IsControl))
                    .GroupBy(title => (title.Title.Trim(), title.Language, title.Type))
                    .Select(group => group.First())
                    .Select(title => new MovieAlternateTitle
                    {
                        Title = title.Title,
                        Language = title.Language,
                        Types = title.Type
                    })
                    .ToList(),
                CleanTitle = resource.Title.CleanMovieTitle(),
                SortTitle = resource.Title,
                Year = resource.Year,
                Runtime = resource.Runtime,
                Overview = resource.Overview,
                Studio = resource.Studio?.Trim(),
                OriginalLanguage = resource.OriginalLanguage?.Trim().ToLowerInvariant(),
                Keywords = (resource.Keywords ?? new List<string>())
                    .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
                    .Select(keyword => keyword.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                LookupPremiere = resource.Premier,
                InCinemas = resource.InCinema,
                PhysicalRelease = resource.PhysicalRelease,
                DigitalRelease = resource.DigitalRelease,
                Genres = resource.Genres ?? new List<string>(),
                Images = (resource.Images ?? new List<TmdbMovieImageResource>())
                    .Select(MapImage)
                    .Where(image => image != null)
                    .ToList()
            };

            movie.UpdateStatus();
            return movie;
        }

        private static MediaCover.MediaCover MapImage(TmdbMovieImageResource image)
        {
            if (image == null || string.IsNullOrWhiteSpace(image.Url))
            {
                return null;
            }

            MediaCoverTypes coverType;
            switch (image.CoverType?.Trim().ToLowerInvariant())
            {
                case "poster":
                    coverType = MediaCoverTypes.Poster;
                    break;
                case "fanart":
                    coverType = MediaCoverTypes.Fanart;
                    break;
                case "clearlogo":
                    coverType = MediaCoverTypes.Clearlogo;
                    break;
                default:
                    return null;
            }

            return new MediaCover.MediaCover
            {
                CoverType = coverType,
                RemoteUrl = image.Url
            };
        }

        private sealed class TmdbMovieResource
        {
            public int TmdbId { get; set; }
            public string ImdbId { get; set; }
            public string Title { get; set; }
            public string OriginalTitle { get; set; }
            public int Runtime { get; set; }
            public int Year { get; set; }
            public string Overview { get; set; }
            public string Studio { get; set; }
            public string OriginalLanguage { get; set; }
            public List<string> Keywords { get; set; }
            public List<TmdbAlternateTitleResource> AlternativeTitles { get; set; }
            public List<TmdbAlternateTitleResource> Translations { get; set; }
            public DateTime? Premier { get; set; }
            public DateTime? InCinema { get; set; }
            public DateTime? PhysicalRelease { get; set; }
            public DateTime? DigitalRelease { get; set; }
            public List<string> Genres { get; set; }
            public List<TmdbMovieImageResource> Images { get; set; }
        }

        private sealed class TmdbAlternateTitleResource
        {
            public string Title { get; set; }
            public string Language { get; set; }
            public string Type { get; set; }
        }

        private sealed class TmdbMovieImageResource
        {
            public string CoverType { get; set; }
            public string Url { get; set; }
        }
    }
}
