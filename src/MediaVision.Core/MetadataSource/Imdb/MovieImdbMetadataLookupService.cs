using System;
using MediaVision.Common.Http;
using MediaVision.Core.Movies;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    // Movie lookup is operationally independent of Series. A custom Movie
    // endpoint never borrows the host or Series credential.
    public class MovieImdbMetadataServiceSettings
    {
        public const string MovieKeyEnvironmentVariable = "MEDIA_VISION_MOVIE_METADATA_API_KEY";

        private readonly IMovieMetadataPreferencesService _preferences;
        private readonly IImdbMetadataServiceSettings _hostMetadata;

        public MovieImdbMetadataServiceSettings(IMovieMetadataPreferencesService preferences,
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
                return string.IsNullOrWhiteSpace(configured)
                    ? _hostMetadata.BaseUrl
                    : configured.Trim().TrimEnd('/');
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
                      Environment.GetEnvironmentVariable(MovieKeyEnvironmentVariable)?.Trim();
            }
        }

        // A custom Movie URL cannot accidentally use a Series or host secret.
        // If it lacks a key it remains explicitly configured, and a request
        // fails instead of silently substituting the other manager's endpoint.
        public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl) &&
                                    (!string.IsNullOrWhiteSpace(_preferences.Get().ImdbApiBaseUrl) ||
                                     !string.IsNullOrWhiteSpace(ApiKey));
    }

    public interface IMovieImdbMetadataLookup : IImdbMetadataLookup
    {
        MovieImdbIdentityCohort GetMovieIdentityCohort(string term) => null;

        System.Collections.Generic.List<ImdbAlternateTitleEntry> GetImportAlternateTitles(string imdbId);

        // Import-only bounded equivalent-spelling rival retrieval. This is
        // independent of the Series manager's metadata provider settings.
        System.Collections.Generic.List<ImdbTitleEntry> SearchTitlesWithDetails(
            string term,
            int? year,
            System.Collections.Generic.IReadOnlyCollection<string> titleTypes,
            int limit = 20);
    }

    public class MovieImdbMetadataLookupService : ImdbMetadataLookupService, IMovieImdbMetadataLookup
    {
        public MovieImdbMetadataLookupService(IHttpClient httpClient,
                                              IImdbIndex localIndex,
                                              MovieImdbMetadataServiceSettings settings,
                                              Logger logger)
            : base(httpClient,
                   localIndex,
                   () => settings.IsConfigured,
                   () => settings.BaseUrl,
                   () => settings.ApiKey,
                   logger)
        {
        }
    }
}
