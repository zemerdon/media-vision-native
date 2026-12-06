using System;
using System.Collections.Generic;
using MediaVision.Core.Configuration;
using Newtonsoft.Json;

namespace MediaVision.Core.MetadataSource
{
    // Series-only operational preferences. This never alters an existing
    // Series.MetadataSource; ownership conversion is a separate operation.
    public class SeriesMetadataPreferences
    {
        public SeriesMetadataSource PrimarySource { get; set; } = SeriesMetadataSource.Tvdb;
        public bool ImdbEnabled { get; set; } = true;
        public bool TvdbEnabled { get; set; } = true;
        public bool TvMazeEnabled { get; set; } = true;

        // Series-only artwork source, independent from metadata ownership.
        // TheTVDB is enabled by default to provide artwork to IMDb-owned Series.
        // Future providers (such as MVArtwork) must not be exposed until ready.
        public string ImdbArtworkSource { get; set; } = "tvdb";

        public bool TmdbEnabled { get; set; }
        public bool FallbackEnabled { get; set; } = true;
        public string ImdbApiBaseUrl { get; set; }

        public IReadOnlyList<SeriesMetadataSource> GetLookupOrder()
        {
            Validate();
            var order = new List<SeriesMetadataSource> { PrimarySource };

            if (FallbackEnabled)
            {
                if (PrimarySource != SeriesMetadataSource.Imdb && ImdbEnabled)
                {
                    order.Add(SeriesMetadataSource.Imdb);
                }

                if (PrimarySource != SeriesMetadataSource.Tvdb && TvdbEnabled)
                {
                    order.Add(SeriesMetadataSource.Tvdb);
                }
            }

            return order;
        }

        public void Validate()
        {
            if (ImdbArtworkSource is not ("tvdb" or "mvartwork" or "disabled"))
            {
                throw new ArgumentException(
                    "Series artwork source must be TheTVDB, MVArtwork or Disabled.");
            }

            if (!ImdbEnabled && !TvdbEnabled)
            {
                throw new ArgumentException("At least one supported Series metadata provider must be enabled.");
            }

            // Full TMDb Series/episode lookup is not implemented yet.
            if (TmdbEnabled || PrimarySource == SeriesMetadataSource.Tmdb)
            {
                throw new ArgumentException("TMDb Series metadata is not yet a supported primary or fallback provider.");
            }

            if ((PrimarySource == SeriesMetadataSource.Imdb && !ImdbEnabled) ||
                (PrimarySource == SeriesMetadataSource.Tvdb && !TvdbEnabled) ||
                !Enum.IsDefined(PrimarySource))
            {
                throw new ArgumentException("The primary Series metadata provider must be supported and enabled.");
            }

            if (!string.IsNullOrWhiteSpace(ImdbApiBaseUrl))
            {
                if (!Uri.TryCreate(ImdbApiBaseUrl.Trim(), UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                    !string.IsNullOrEmpty(uri.UserInfo) ||
                    !string.IsNullOrEmpty(uri.Query) ||
                    !string.IsNullOrEmpty(uri.Fragment))
                {
                    throw new ArgumentException("IMDb API endpoint must be an HTTP(S) base URL without credentials or query parameters.");
                }
            }
        }
    }

    public interface ISeriesMetadataPreferencesService
    {
        SeriesMetadataPreferences Get();
        void Save(SeriesMetadataPreferences preferences);
        bool HasCustomApiKey();
        string GetCustomApiKey();
        void SetCustomApiKey(string apiKey);
    }

    public class SeriesMetadataPreferencesService : ISeriesMetadataPreferencesService
    {
        // Namespaced key; never read a Movie setting or use one as a fallback.
        private const string ConfigKey = "seriesmetadatapreferences";
        private const string ApiKeyConfigKey = "seriesmetadataapikey";
        private readonly IConfigRepository _repository;

        public SeriesMetadataPreferencesService(IConfigRepository repository)
        {
            _repository = repository;
        }

        public SeriesMetadataPreferences Get()
        {
            var row = _repository.Get(ConfigKey);
            if (string.IsNullOrWhiteSpace(row?.Value))
            {
                return new SeriesMetadataPreferences { ImdbEnabled = false };
            }

            var settings = JsonConvert.DeserializeObject<SeriesMetadataPreferences>(row.Value) ??
                           new SeriesMetadataPreferences();
            settings.Validate();
            return settings;
        }

        public void Save(SeriesMetadataPreferences settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            settings.Validate();
            _repository.Upsert(ConfigKey, JsonConvert.SerializeObject(settings));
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
            // Separate Series-only secret. The GET endpoint never echoes it.
            _repository.Upsert(ApiKeyConfigKey, apiKey?.Trim() ?? string.Empty);
        }
    }
}
