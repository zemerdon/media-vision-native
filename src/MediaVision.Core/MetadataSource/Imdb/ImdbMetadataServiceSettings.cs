using System;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbMetadataServiceSettings
    {
        string BaseUrl { get; }
        string ApiKey { get; }
        bool IsConfigured { get; }
    }

    public class ImdbMetadataServiceSettings : IImdbMetadataServiceSettings
    {
        public const string BaseUrlEnvironmentVariable = "MEDIA_VISION_METADATA_API_URL";
        public const string ApiKeyEnvironmentVariable = "MEDIA_VISION_METADATA_API_KEY";
        private const string LegacyBaseUrlEnvironmentVariable = "SERIESVISION_METADATA_API_URL";
        private const string LegacyApiKeyEnvironmentVariable = "SERIESVISION_METADATA_API_KEY";

        public string BaseUrl => (Environment.GetEnvironmentVariable(BaseUrlEnvironmentVariable) ??
                                  Environment.GetEnvironmentVariable(LegacyBaseUrlEnvironmentVariable))?.Trim().TrimEnd('/');
        public string ApiKey => (Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable) ??
                                 Environment.GetEnvironmentVariable(LegacyApiKeyEnvironmentVariable))?.Trim();
        public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(ApiKey);
    }
}
