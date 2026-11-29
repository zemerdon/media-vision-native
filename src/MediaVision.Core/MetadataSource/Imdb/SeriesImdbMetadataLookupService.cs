using System;
using MediaVision.Common.Http;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface ISeriesImdbMetadataLookup : IImdbMetadataLookup
    {
        // A legacy API or unavailable local evidence has no complete
        // normalized cohort. Never interpret null as a proven empty set.
        SeriesImdbIdentityCohort GetSeriesIdentityCohort(string term) => null;

        // Null means alias evidence unavailable (including a legacy local
        // index with no alternate-title catalogue); an empty list is an
        // actual successful catalogue response.
        System.Collections.Generic.List<ImdbAlternateTitleEntry> GetImportAlternateTitles(string imdbId) => null;

        System.Collections.Generic.List<ImdbEpisodeEntry> GetImportEpisodes(string imdbId) => null;

        // Import-only enrichment; ordinary Series searches stay on the fast path.
        System.Collections.Generic.List<ImdbTitleEntry> SearchTitlesWithDetails(
            string term,
            int? year,
            System.Collections.Generic.IReadOnlyCollection<string> titleTypes,
            int limit = 20);
    }

    public class SeriesImdbMetadataServiceSettings
    {
        public const string SeriesKeyEnvironmentVariable = "MEDIA_VISION_SERIES_METADATA_API_KEY";
        private const string LegacySeriesKeyEnvironmentVariable = "SERIESVISION_SERIES_METADATA_API_KEY";

        private readonly ISeriesMetadataPreferencesService _preferences;
        private readonly IImdbMetadataServiceSettings _hostMetadata;

        public SeriesImdbMetadataServiceSettings(ISeriesMetadataPreferencesService preferences,
                                                  IImdbMetadataServiceSettings hostMetadata)
        {
            _preferences = preferences;
            _hostMetadata = hostMetadata;
        }

        public string BaseUrl
        {
            get
            {
                var configured = _preferences.Get().ImdbApiBaseUrl;
                return string.IsNullOrWhiteSpace(configured) ? _hostMetadata.BaseUrl : configured.Trim().TrimEnd('/');
            }
        }

        public string ApiKey
        {
            get
            {
                var configured = _preferences.Get().ImdbApiBaseUrl;
                return string.IsNullOrWhiteSpace(configured)
                    ? _hostMetadata.ApiKey
                    : _preferences.GetCustomApiKey() ??
                      (Environment.GetEnvironmentVariable(SeriesKeyEnvironmentVariable) ??
                       Environment.GetEnvironmentVariable(LegacySeriesKeyEnvironmentVariable))?.Trim();
            }
        }

        // An explicitly configured Series server must never silently select
        // the local IMDb index when its credential is missing or rotated.
        // Attempting the remote call will fail closed and permit configured
        // TVDB availability fallback through SeriesSearchService.
        public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl) &&
                                    (!string.IsNullOrWhiteSpace(_preferences.Get().ImdbApiBaseUrl) ||
                                     !string.IsNullOrWhiteSpace(ApiKey));
    }

    public class SeriesImdbMetadataLookupService : ImdbMetadataLookupService, ISeriesImdbMetadataLookup
    {
        public SeriesImdbMetadataLookupService(IHttpClient httpClient,
                                               IImdbIndex localIndex,
                                               SeriesImdbMetadataServiceSettings settings,
                                               Logger logger)
            : base(httpClient, localIndex, () => settings.IsConfigured, () => settings.BaseUrl, () => settings.ApiKey, logger)
        {
        }
    }
}
