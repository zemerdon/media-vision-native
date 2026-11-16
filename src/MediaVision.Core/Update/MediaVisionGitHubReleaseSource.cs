using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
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

        private const string PublicFeed = "https://github.com/" + OfficialRepository + "/releases.atom";
        private static readonly Regex PublicTag = new(
            @"^v[0-9]+[.][0-9]+[.][0-9]+(?:[.][0-9]+)?$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private readonly IHttpClient _httpClient;
        private readonly object _releaseCacheLock = new();
        private readonly Dictionary<string, (DateTime Expires, MediaVisionReleaseManifest Manifest)> _manifestCache =
            new(StringComparer.Ordinal);
        private readonly object _manifestCacheLock = new();
        private (DateTime Expires, List<MediaVisionGitHubRelease> Releases) _releaseCache;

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
            lock (_releaseCacheLock)
            {
                if (_releaseCache.Expires > DateTime.UtcNow &&
                    _releaseCache.Releases != null)
                {
                    return _releaseCache.Releases;
                }
            }

            // Stable is the sole public release stream. Never spend
            // anonymous GitHub REST quota enumerating retired prereleases.
            // Each Atom entry must still carry an official, verified
            // Stable release manifest before it can become an update.
            var releases = GetPublicFeedReleases();

            if (releases != null && releases.Count > 0)
            {
                lock (_releaseCacheLock)
                {
                    _releaseCache = (DateTime.UtcNow.AddMinutes(5), releases);
                }
            }

            return releases ?? new List<MediaVisionGitHubRelease>();
        }

        private List<MediaVisionGitHubRelease> GetPublicFeedReleases()
        {
            var request = new HttpRequestBuilder(PublicFeed)
                .SetHeader("Accept", "application/atom+xml")
                .SetHeader("User-Agent", "Media-Vision")
                .AllowRedirect()
                .Build();
            var contents = _httpClient.Get(request).Content;
            if (string.IsNullOrWhiteSpace(contents) || contents.Length > 1024 * 1024)
            {
                throw new InvalidOperationException("Invalid public release feed length.");
            }

            // Disable XML DTD and external entities, and never trust an Atom
            // entry's arbitrary links as a package or manifest download URL.
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 1024 * 1024
            };
            using var reader = XmlReader.Create(new StringReader(contents), settings);
            var document = XDocument.Load(reader);
            XNamespace atom = "http://www.w3.org/2005/Atom";
            var releases = new List<MediaVisionGitHubRelease>();
            foreach (var entry in document.Root?.Elements(atom + "entry").Take(20)
                     ?? Enumerable.Empty<XElement>())
            {
                var href = entry.Elements(atom + "link")
                    .Where(link => (string)link.Attribute("rel") == "alternate")
                    .Select(link => (string)link.Attribute("href"))
                    .FirstOrDefault();
                const string prefix = "https://github.com/" + OfficialRepository + "/releases/tag/";
                if (href == null || !href.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var tag = href.Substring(prefix.Length);
                if (!PublicTag.IsMatch(tag))
                {
                    continue;
                }

                var manifestUrl = "https://github.com/" + OfficialRepository +
                    "/releases/download/" + tag + "/release-manifest.json";
                var release = new MediaVisionGitHubRelease
                {
                    TagName = tag,
                    HtmlUrl = href,
                    Body = (string)entry.Element(atom + "content") ?? string.Empty,
                    Assets = new List<MediaVisionGitHubReleaseAsset>
                    {
                        new() { Name = "release-manifest.json", BrowserDownloadUrl = manifestUrl }
                    }
                };

                // This read uses the fixed official GitHub download path,
                // then the caller will independently verify the complete
                // manifest identity, channel, URLs and SHA256 fields.
                try
                {
                    var manifest = GetManifest(release);
                    if (manifest?.SchemaVersion != 1 ||
                        manifest.Release?.Tag != tag ||
                        manifest.Repository != OfficialRepository ||
                        manifest.Artifacts == null)
                    {
                        continue;
                    }

                    if (manifest.Release.Channel != "stable")
                    {
                        continue;
                    }

                    release.Prerelease = false;
                    release.PublishedAt = manifest.Release.PublishedAt;
                    release.Assets.AddRange(manifest.Artifacts.Select(asset =>
                        new MediaVisionGitHubReleaseAsset
                        {
                            Name = asset.FileName,
                            Size = asset.Size,
                            BrowserDownloadUrl = asset.Url,
                            Digest = "sha256:" + asset.Sha256
                        }));
                    releases.Add(release);
                }
                catch (Exception ex) when (ex is HttpException or WebException or
                                         JsonException or InvalidOperationException)
                {
                    // One removed or incomplete entry should not take the
                    // whole update page offline.
                }
            }

            return releases;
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
