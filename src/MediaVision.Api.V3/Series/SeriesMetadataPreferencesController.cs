using System;
using MediaVision.Common.Http;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    public class SeriesMetadataPreferencesResource : SeriesMetadataPreferences
    {
        public bool HasCustomApiKey { get; set; }
        public string NewImdbApiKey { get; set; }
        public bool ClearImdbApiKey { get; set; }
    }

    public class SeriesMetadataConnectionResult
    {
        public bool IsConfigured { get; set; }
        public bool IsReachable { get; set; }
        public string Message { get; set; }
    }

    [V3ApiController("series/metadata-preferences")]
    public class SeriesMetadataPreferencesController : Controller
    {
        private readonly ISeriesMetadataPreferencesService _preferencesService;
        private readonly SeriesImdbMetadataServiceSettings _settings;
        private readonly IHttpClient _httpClient;
        private readonly IMvArtworkLibrarySync _artworkSync;

        public SeriesMetadataPreferencesController(ISeriesMetadataPreferencesService preferencesService,
                                                   SeriesImdbMetadataServiceSettings settings,
                                                   IHttpClient httpClient,
                                                   IMvArtworkLibrarySync artworkSync)
        {
            _preferencesService = preferencesService;
            _settings = settings;
            _httpClient = httpClient;
            _artworkSync = artworkSync;
        }

        [HttpGet]
        public ActionResult<SeriesMetadataPreferencesResource> GetPreferences()
        {
            var settings = _preferencesService.Get();

            return new SeriesMetadataPreferencesResource
            {
                PrimarySource = settings.PrimarySource,
                ImdbEnabled = settings.ImdbEnabled,
                TvdbEnabled = settings.TvdbEnabled,
                TvMazeEnabled = settings.TvMazeEnabled,
                ImdbArtworkSource = settings.ImdbArtworkSource,
                TmdbEnabled = settings.TmdbEnabled,
                FallbackEnabled = settings.FallbackEnabled,
                ImdbApiBaseUrl = settings.ImdbApiBaseUrl,
                HasCustomApiKey = _preferencesService.HasCustomApiKey()
            };
        }

        [HttpGet("test-connection")]
        public ActionResult<SeriesMetadataConnectionResult> TestConnection()
        {
            if (!_settings.IsConfigured || string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                return new SeriesMetadataConnectionResult
                {
                    IsConfigured = false,
                    IsReachable = false,
                    Message = "Series IMDb API URL or credential is not configured."
                };
            }

            try
            {
                var request = new HttpRequestBuilder(_settings.BaseUrl)
                    .Resource("api/v1/series/tt0903747")
                    .Accept(HttpAccept.Json)
                    .SetHeader("X-Series-Vision-Key", _settings.ApiKey)
                    .Build();
                var response = _httpClient.Get(request);
                var available = (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;

                return new SeriesMetadataConnectionResult
                {
                    IsConfigured = true,
                    IsReachable = available,
                    Message = available ? "Series IMDb metadata service is reachable." : "Series IMDb metadata service returned an error."
                };
            }
            catch (Exception)
            {
                return new SeriesMetadataConnectionResult
                {
                    IsConfigured = true,
                    IsReachable = false,
                    Message = "Unable to connect to the configured Series IMDb metadata service."
                };
            }
        }

        [HttpPut]
        public ActionResult<SeriesMetadataPreferencesResource> SavePreferences(
            [FromBody] SeriesMetadataPreferencesResource resource)
        {
            if (resource == null)
            {
                throw new BadRequestException("Series metadata preferences are required.");
            }

            if (resource.ClearImdbApiKey && !string.IsNullOrWhiteSpace(resource.NewImdbApiKey))
            {
                throw new BadRequestException("Choose either replace or clear Series API key.");
            }

            var settings = new SeriesMetadataPreferences
            {
                PrimarySource = resource.PrimarySource,
                ImdbEnabled = resource.ImdbEnabled,
                TvdbEnabled = resource.TvdbEnabled,
                TvMazeEnabled = resource.TvMazeEnabled,
                ImdbArtworkSource = resource.ImdbArtworkSource,
                TmdbEnabled = resource.TmdbEnabled,
                FallbackEnabled = resource.FallbackEnabled,
                ImdbApiBaseUrl = resource.ImdbApiBaseUrl?.Trim()
            };

            try
            {
                settings.Validate();
                _preferencesService.Save(settings);
                _artworkSync.RequestSync();
                if (resource.ClearImdbApiKey)
                {
                    _preferencesService.SetCustomApiKey(null);
                }
                else if (!string.IsNullOrWhiteSpace(resource.NewImdbApiKey))
                {
                    _preferencesService.SetCustomApiKey(resource.NewImdbApiKey);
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
