using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Http;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Metadata;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbMoviePresentationEnricher : IImdbMoviePresentationEnricher
    {
        private const string CompatibilityMetadataBaseUrl = "https://api.radarr.video";

        private readonly IHttpClient _httpClient;
        private readonly IMovieMetadataConfigService _metadataConfigService;
        private readonly Logger _logger;

        public ImdbMoviePresentationEnricher(
            IHttpClient httpClient,
            IMovieMetadataConfigService metadataConfigService,
            Logger logger)
        {
            _httpClient = httpClient;
            _metadataConfigService = metadataConfigService;
            _logger = logger;
        }

        public void Enrich(Movie movie)
        {
            if (movie == null ||
                movie.MetadataSource != MovieMetadataSource.Imdb ||
                string.IsNullOrWhiteSpace(movie.ImdbId))
            {
                return;
            }

            var needsTmdbId = movie.TmdbId <= 0;
            var needsImages = movie.Images == null || movie.Images.Count == 0;
            var needsOverview = string.IsNullOrWhiteSpace(movie.Overview);
            var needsTranslations =
                movie.AlternateTitles == null ||
                movie.AlternateTitles.All(alternate =>
                    !string.Equals(
                        alternate.Types,
                        "translation",
                        StringComparison.OrdinalIgnoreCase));

            try
            {
                var request = new HttpRequestBuilder(CompatibilityMetadataBaseUrl)
                    .Resource($"v1/movie/imdb/{movie.ImdbId}")
                    .Accept(HttpAccept.Json)
                    .Build();

                request.AllowAutoRedirect = true;
                request.SuppressHttpError = true;
                request.LogResponseContent = false;

                var enrichmentTimer = System.Diagnostics.Stopwatch.StartNew();
                var response = _httpClient.Get<List<MoviePresentationResource>>(request);
                _logger.Debug(
                    "Optional IMDb Movie presentation request completed in {0}ms, HTTP {1}",
                    enrichmentTimer.ElapsedMilliseconds,
                    (int)response.StatusCode);
                if (response.HasHttpError)
                {
                    // A missing optional presentation record is normal for
                    // some valid IMDb movies. Avoid recurring health-noise;
                    // rate limits/server failures remain actionable warnings.
                    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        _logger.Debug("Optional presentation unavailable for IMDb {0}: HTTP 404", movie.ImdbId);
                    }
                    else
                    {
                        _logger.Warn(
                            "Optional Movie presentation enrichment returned HTTP {0} for IMDb {1}; preserving existing Movie metadata",
                            (int)response.StatusCode,
                            movie.ImdbId);
                    }

                    return;
                }

                var resources = response.Resource ?? new List<MoviePresentationResource>();

                // The optional presentation provider may return unrelated
                // movies. Preserve IMDb ownership and existing fields unless
                // the external response explicitly agrees on the same ID.
                var enrichment = resources.FirstOrDefault(candidate =>
                    Parser.Parser.NormalizeImdbId(candidate.ImdbId) == movie.ImdbId);

                if (enrichment == null)
                {
                    return;
                }

                if (needsTmdbId && enrichment.TmdbId > 0)
                {
                    movie.TmdbId = enrichment.TmdbId;
                }

                if (needsOverview && !string.IsNullOrWhiteSpace(enrichment.Overview))
                {
                    movie.Overview = enrichment.Overview;
                }

                if (!string.IsNullOrWhiteSpace(enrichment.Studio))
                {
                    movie.Studio = enrichment.Studio.Trim();
                }

                if (!string.IsNullOrWhiteSpace(enrichment.OriginalLanguage))
                {
                    movie.OriginalLanguage = enrichment.OriginalLanguage.Trim().ToLowerInvariant();
                }

                if (enrichment.Keywords?.Count > 0)
                {
                    movie.Keywords = enrichment.Keywords
                        .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
                        .Select(keyword => keyword.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }

                var certificationCountry = _metadataConfigService
                    .GetConfig()
                    .CertificationCountry
                    .ToString();

                movie.Certification = enrichment.Certifications?
                    .FirstOrDefault(certification =>
                        string.Equals(
                            certification.Country,
                            certificationCountry,
                            StringComparison.OrdinalIgnoreCase))?
                    .Certification ?? string.Empty;

                movie.CollectionTitle =
                    enrichment.Collection?.Name?.Trim() ?? string.Empty;
                movie.CollectionTmdbId = enrichment.Collection?.TmdbId ?? 0;

                if (enrichment.InCinema.HasValue)
                {
                    movie.InCinemas = enrichment.InCinema;
                }

                if (enrichment.PhysicalRelease.HasValue)
                {
                    movie.PhysicalRelease = enrichment.PhysicalRelease;
                }

                if (enrichment.DigitalRelease.HasValue)
                {
                    movie.DigitalRelease = enrichment.DigitalRelease;
                }

                movie.UpdateStatus();

                if (needsImages && enrichment.Images?.Count > 0)
                {
                    movie.Images = enrichment.Images
                                             .Select(MapImage)
                                             .Where(image => image != null)
                                             .ToList();
                }

                if (enrichment.Translations?.Count > 0)
                {
                    var translations = enrichment.Translations
                        .Where(translation =>
                            !string.IsNullOrWhiteSpace(translation.Title) &&
                            !string.IsNullOrWhiteSpace(translation.Language))
                        .Select((translation, index) => new MovieAlternateTitle
                        {
                            Ordering = index,
                            Title = translation.Title.Trim(),
                            Language = translation.Language.Trim(),
                            Types = "translation",
                            IsOriginalTitle = false
                        });

                    movie.AlternateTitles = translations
                        .Concat(movie.AlternateTitles ?? new List<MovieAlternateTitle>())
                        .GroupBy(
                            alternate =>
                                $"{alternate.Language?.Trim().ToLowerInvariant()}\u001f{alternate.Title?.Trim()}",
                            StringComparer.OrdinalIgnoreCase)
                        .Select(group => group.First())
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Unable to enrich IMDb Movie {0} with optional presentation metadata; preserving existing Movie metadata",
                    movie.ImdbId);
            }
        }

        private static MediaCover.MediaCover MapImage(MoviePresentationImageResource image)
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

        public sealed class MoviePresentationResource
        {
            public int TmdbId { get; set; }
            public string ImdbId { get; set; }
            public string Overview { get; set; }
            public string Studio { get; set; }
            public string OriginalLanguage { get; set; }
            public List<string> Keywords { get; set; }
            public DateTime? InCinema { get; set; }
            public DateTime? PhysicalRelease { get; set; }
            public DateTime? DigitalRelease { get; set; }
            public List<MoviePresentationCertificationResource> Certifications { get; set; }
            public MoviePresentationCollectionResource Collection { get; set; }
            public List<MoviePresentationImageResource> Images { get; set; }
            public List<MoviePresentationTranslationResource> Translations { get; set; }
        }

        public sealed class MoviePresentationCertificationResource
        {
            public string Country { get; set; }
            public string Certification { get; set; }
        }

        public sealed class MoviePresentationCollectionResource
        {
            public int TmdbId { get; set; }
            public string Name { get; set; }
        }

        public sealed class MoviePresentationTranslationResource
        {
            public string Title { get; set; }
            public string Language { get; set; }
        }

        public sealed class MoviePresentationImageResource
        {
            public string CoverType { get; set; }
            public string Url { get; set; }
        }
    }
}
