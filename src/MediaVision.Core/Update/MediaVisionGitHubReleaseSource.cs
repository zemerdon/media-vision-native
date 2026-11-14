using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Http;
using Newtonsoft.Json;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionGitHubReleaseSource
    {
        List<MediaVisionGitHubRelease> GetReleases();
        MediaVisionReleaseManifest GetManifest(MediaVisionGitHubRelease release);
    }

    public class MediaVisionGitHubReleaseSource : IMediaVisionGitHubReleaseSource
    {
        public const string OfficialRepository = "zemerdon/media-vision-native";
        private const string GitHubApiVersion = "2022-11-28";
        private const string GitHubApiBase = "https://api.github.com/repos/" + OfficialRepository;

        private readonly IHttpClient _httpClient;
        private readonly Dictionary<string, (DateTime Expires, MediaVisionReleaseManifest Manifest)> _manifestCache =
            new(StringComparer.Ordinal);
        private readonly object _manifestCacheLock = new();

        public static string GetPublicAssetApiUrl(long assetId)
        {
            if (assetId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(assetId));
            }

            return GitHubApiBase + "/releases/assets/" + assetId;
        }

        public MediaVisionGitHubReleaseSource(IHttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public List<MediaVisionGitHubRelease> GetReleases()
        {
            var request = new HttpRequestBuilder(GitHubApiBase)
                .Resource("releases")
                .AddQueryParam("per_page", 100)
                .SetHeader("Accept", "application/vnd.github+json")
                .SetHeader("X-GitHub-Api-Version", GitHubApiVersion)
                .SetHeader("User-Agent", "Media-Vision")
                .Build();

            return _httpClient.Get<List<MediaVisionGitHubRelease>>(request).Resource;
        }

        public MediaVisionReleaseManifest GetManifest(MediaVisionGitHubRelease release)
        {
            var manifestAsset = release?.Assets?
                .SingleOrDefault(asset =>
                    string.Equals(
                        asset.Name,
                        "release-manifest.json",
                        StringComparison.OrdinalIgnoreCase));

            if (manifestAsset == null)
            {
                return null;
            }

            // GitHub reuploads receive a new immutable asset identity.
            // Cache by that identity and digest, never by an unverified tag
            // alone. This reduces repeat anonymous API calls on the Updates
            // screen without suppressing the caller's manifest validation.
            var cacheKey = string.Join(
                "|",
                release.TagName,
                manifestAsset.Id,
                manifestAsset.Size,
                manifestAsset.Digest,
                manifestAsset.BrowserDownloadUrl);

            lock (_manifestCacheLock)
            {
                if (_manifestCache.TryGetValue(cacheKey, out var cached) &&
                    cached.Expires > DateTime.UtcNow)
                {
                    return cached.Manifest;
                }
            }

            // Browser download URLs intermittently return 504 from GitHub
            // even when the canonical public asset API is healthy. Prefer
            // the public asset API for known GitHub release asset identities.
            // Keep the original URL only as a compatibility fallback for
            // old releases that predate asset IDs or an unavailable API.
            if (manifestAsset.Id > 0)
            {
                try
                {
                    var apiRequest = new HttpRequestBuilder(
                            GetPublicAssetApiUrl(manifestAsset.Id))
                        .SetHeader("Accept", "application/octet-stream")
                        .SetHeader("X-GitHub-Api-Version", GitHubApiVersion)
                        .SetHeader("User-Agent", "Media-Vision")
                        .AllowRedirect()
                        .Build();
                    var manifest = _httpClient
                        .Get<MediaVisionReleaseManifest>(apiRequest)
                        .Resource;

                    // A 200 response containing asset metadata (rather
                    // than manifest bytes) is not a usable manifest.
                    if (manifest?.SchemaVersion == 1)
                    {
                        CacheManifest(cacheKey, manifest);
                        return manifest;
                    }
                }
                catch (HttpException)
                {
                    // Public asset API gateway is unavailable; the ordinary
                    // URL is still a valid compatibility fallback.
                }
                catch (System.Net.WebException)
                {
                    // Public asset API transport is unavailable.
                }
                catch (JsonException)
                {
                    // A JSON asset metadata response is not the manifest.
                }
            }

            var fallbackRequest = new HttpRequestBuilder(manifestAsset.BrowserDownloadUrl)
                .SetHeader("Accept", "application/json")
                .SetHeader("User-Agent", "Media-Vision")
                .AllowRedirect()
                .Build();
            var fallback = _httpClient
                .Get<MediaVisionReleaseManifest>(fallbackRequest)
                .Resource;
            if (fallback?.SchemaVersion == 1)
            {
                CacheManifest(cacheKey, fallback);
            }

            return fallback;
        }

        private void CacheManifest(string key, MediaVisionReleaseManifest manifest)
        {
            lock (_manifestCacheLock)
            {
                // Deliberately small and process-local; no media state,
                // user configuration or credentials are cached.
                if (_manifestCache.Count >= 40)
                {
                    _manifestCache.Clear();
                }

                _manifestCache[key] = (DateTime.UtcNow.AddMinutes(10), manifest);
            }
        }
    }

    public class MediaVisionGitHubRelease
    {
        [JsonProperty("tag_name")]
        public string TagName { get; set; }

        [JsonProperty("html_url")]
        public string HtmlUrl { get; set; }

        [JsonProperty("body")]
        public string Body { get; set; }

        [JsonProperty("draft")]
        public bool Draft { get; set; }

        [JsonProperty("prerelease")]
        public bool Prerelease { get; set; }

        [JsonProperty("published_at")]
        public DateTime? PublishedAt { get; set; }

        [JsonProperty("assets")]
        public List<MediaVisionGitHubReleaseAsset> Assets { get; set; } = new();
    }

    public class MediaVisionGitHubReleaseAsset
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("browser_download_url")]
        public string BrowserDownloadUrl { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("digest")]
        public string Digest { get; set; }
    }
}
