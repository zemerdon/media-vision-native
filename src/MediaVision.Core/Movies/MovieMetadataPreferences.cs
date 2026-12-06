using System;
using System.Collections.Generic;
using MediaVision.Core.Configuration;
using MediaVision.Core.MetadataSource;
using Newtonsoft.Json;

namespace MediaVision.Core.Movies
{
    // Operational Movie-only lookup preferences, never read Series keys.
    // Does not migrate existing Movie identities or alter media files.
    public class MovieMetadataPreferences
    {
        public MovieMetadataSource PrimarySource { get; set; } = MovieMetadataSource.Tmdb;
        public bool ImdbEnabled { get; set; } = true;
        public bool TmdbEnabled { get; set; } = true;
        public bool WikidataEnabled { get; set; }
        public bool FallbackEnabled { get; set; } = true;
        public string ImdbApiBaseUrl { get; set; }

        // Movie-only artwork selection; independent of Series and Movie
        // metadata ownership. Native TMDB art remains the default.
        public string ArtworkSource { get; set; } = "tmdb";

        public void Validate()
        {
            if (ArtworkSource is not ("tmdb" or "mvartwork" or "disabled"))
            {
                throw new ArgumentException(
                    "Movie artwork source must be TMDB, MVArtwork or Disabled.");
            }

            if (!ImdbEnabled && !TmdbEnabled)
            {
                throw new ArgumentException("Enable at least one Movie metadata provider.");
            }

            if (!Enum.IsDefined(PrimarySource) ||
                (PrimarySource == MovieMetadataSource.Imdb && !ImdbEnabled) ||
                (PrimarySource == MovieMetadataSource.Tmdb && !TmdbEnabled))
            {
                throw new ArgumentException("The primary Movie provider must be enabled and supported.");
            }

            if (!string.IsNullOrWhiteSpace(ImdbApiBaseUrl))
            {
                if (!Uri.TryCreate(ImdbApiBaseUrl.Trim(), UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                    !string.IsNullOrEmpty(uri.UserInfo) ||
                    !string.IsNullOrEmpty(uri.Query) ||
                    !string.IsNullOrEmpty(uri.Fragment))
                {
                    throw new ArgumentException("Movie IMDb API endpoint must be an HTTP(S) base URL without credentials or query parameters.");
                }
            }
        }

        public IReadOnlyList<MovieMetadataSource> GetLookupOrder()
        {
            Validate();
            var result = new List<MovieMetadataSource> { PrimarySource };

            if (FallbackEnabled)
            {
                if (PrimarySource != MovieMetadataSource.Imdb && ImdbEnabled)
                {
                    result.Add(MovieMetadataSource.Imdb);
                }

                if (PrimarySource != MovieMetadataSource.Tmdb && TmdbEnabled)
                {
                    result.Add(MovieMetadataSource.Tmdb);
                }
            }

            return result;
        }
    }

    public interface IMovieMetadataPreferencesService
    {
        MovieMetadataPreferences Get();
        void Save(MovieMetadataPreferences preferences);
        bool HasCustomApiKey();
        string GetCustomApiKey();
        void SetCustomApiKey(string apiKey);
    }

    public class MovieMetadataPreferencesService : IMovieMetadataPreferencesService
    {
        private const string ConfigKey = "moviemetadatapreferences";
        private const string ApiKeyConfigKey = "moviemetadataapikey";
        private readonly IConfigRepository _repository;

        public MovieMetadataPreferencesService(IConfigRepository repository)
        {
            _repository = repository;
        }

        public MovieMetadataPreferences Get()
        {
            var row = _repository.Get(ConfigKey);
            var result = string.IsNullOrWhiteSpace(row?.Value)
                ? new MovieMetadataPreferences { ImdbEnabled = false, WikidataEnabled = true }
                : JsonConvert.DeserializeObject<MovieMetadataPreferences>(row.Value) ??
                  new MovieMetadataPreferences();
            result.Validate();
            return result;
        }

        public void Save(MovieMetadataPreferences preferences)
        {
            ArgumentNullException.ThrowIfNull(preferences);
            preferences.Validate();
            _repository.Upsert(ConfigKey, JsonConvert.SerializeObject(preferences));
        }

        public bool HasCustomApiKey()
        {
            return !string.IsNullOrWhiteSpace(GetCustomApiKey());
        }

        public string GetCustomApiKey()
        {
            return _repository.Get(ApiKeyConfigKey)?.Value;
        }

        public void SetCustomApiKey(string apiKey)
        {
            // Never read/write the Series credential or the shared host key.
            _repository.Upsert(ApiKeyConfigKey, apiKey?.Trim() ?? string.Empty);
        }
    }
}
