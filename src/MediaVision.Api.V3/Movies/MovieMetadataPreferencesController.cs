using System;
using MediaVision.Common.Http;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.Wikidata;
using MediaVision.Core.Movies;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    public class MovieMetadataPreferencesResource : MovieMetadataPreferences
    {
        public bool HasCustomApiKey { get; set; }
        public string NewImdbApiKey { get; set; }
        public bool ClearImdbApiKey { get; set; }
    }

    public class MovieMetadataConnectionResult
    {
        public bool IsConfigured { get; set; }
        public bool IsReachable { get; set; }
        public string Message { get; set; }
    }

    [V3ApiController("movie/metadata-preferences")]
    public class MovieMetadataPreferencesController : Controller
    {
        private readonly IMovieMetadataPreferencesService _preferences;
        private readonly MovieImdbMetadataServiceSettings _settings;
        private readonly IHttpClient _httpClient;
        private readonly IMvArtworkLibrarySync _artworkSync;
        private readonly IWikidataMovieLookup _wikidata;

        public MovieMetadataPreferencesController(IMovieMetadataPreferencesService preferences,
                                                  MovieImdbMetadataServiceSettings settings,
                                                  IHttpClient httpClient,
                                                  IMvArtworkLibrarySync artworkSync,
                                                  IWikidataMovieLookup wikidata)
        {
            _preferences = preferences;
            _settings = settings;
            _httpClient = httpClient;
            _artworkSync = artworkSync;
            _wikidata = wikidata;
        }

        [HttpGet]
        public ActionResult<MovieMetadataPreferencesResource> GetPreferences()
        {
            var settings = _preferences.Get();
            return new MovieMetadataPreferencesResource
            {
                PrimarySource = settings.PrimarySource,
                ImdbEnabled = settings.ImdbEnabled,
                TmdbEnabled = settings.TmdbEnabled,
                WikidataEnabled = settings.WikidataEnabled,
                FallbackEnabled = settings.FallbackEnabled,
                ImdbApiBaseUrl = settings.ImdbApiBaseUrl,
                ArtworkSource = settings.ArtworkSource,
                HasCustomApiKey = _preferences.HasCustomApiKey()
            };
        }

        [HttpGet("test-connection")]
        public ActionResult<MovieMetadataConnectionResult> TestConnection()
        {
            if (!_settings.IsConfigured || string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                return new MovieMetadataConnectionResult
                {
                    IsConfigured = false,
                    IsReachable = false,
                    Message = "Movie IMDb API URL or credential is not configured."
                };
            }

            try
            {
                var request = new HttpRequestBuilder(_settings.BaseUrl)
                    .Resource("api/v1/titles/tt0111161")
                    .Accept(HttpAccept.Json)
                    .SetHeader("X-Series-Vision-Key", _settings.ApiKey)
                    .Build();

                var response = _httpClient.Get(request);
                var available = (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;
                return new MovieMetadataConnectionResult
                {
                    IsConfigured = true,
                    IsReachable = available,
                    Message = available ? "Movie IMDb metadata service is reachable." :
                                          "Movie IMDb metadata service returned an error."
                };
            }
            catch (Exception)
            {
                return new MovieMetadataConnectionResult
                {
                    IsConfigured = true,
                    IsReachable = false,
                    Message = "Unable to connect to the configured Movie IMDb metadata service."
                };
            }
        }

        [HttpGet("test-wikidata")]
        public ActionResult<MovieMetadataConnectionResult> TestWikidata()
        {
            var enabled = _preferences.Get().WikidataEnabled;
            if (!enabled)
            {
                return new MovieMetadataConnectionResult
                {
                    Message = "Wikidata is disabled in saved Movie settings."
                };
            }

            var status = _wikidata.TestConnection();
            return new MovieMetadataConnectionResult
            {
                IsConfigured = true,
                IsReachable = status == "ok",
                Message = status == "ok" ? "Wikidata is reachable." : $"Wikidata connection: {status.Replace('_', ' ')}."
            };
        }

        [HttpPut]
        public ActionResult<MovieMetadataPreferencesResource> SavePreferences(
            [FromBody] MovieMetadataPreferencesResource resource)
        {
            if (resource == null)
            {
                throw new BadRequestException("Movie metadata preferences are required.");
            }

            if (resource.ClearImdbApiKey && !string.IsNullOrWhiteSpace(resource.NewImdbApiKey))
            {
                throw new BadRequestException("Choose either replace or clear Movie API key.");
            }

            var settings = new MovieMetadataPreferences
            {
                PrimarySource = resource.PrimarySource,
                ImdbEnabled = resource.ImdbEnabled,
                TmdbEnabled = resource.TmdbEnabled,
                WikidataEnabled = resource.WikidataEnabled,
                FallbackEnabled = resource.FallbackEnabled,
                ImdbApiBaseUrl = resource.ImdbApiBaseUrl?.Trim(),
                ArtworkSource = resource.ArtworkSource
            };

            try
            {
                settings.Validate();
                _preferences.Save(settings);
                _artworkSync.RequestSync();
                if (resource.ClearImdbApiKey)
                {
                    _preferences.SetCustomApiKey(null);
                }
                else if (!string.IsNullOrWhiteSpace(resource.NewImdbApiKey))
                {
                    _preferences.SetCustomApiKey(resource.NewImdbApiKey);
                }
            }
            catch (ArgumentException ex)
            {
                throw new BadRequestException(ex.Message);
            }

            return GetPreferences();
        }
    }
}
