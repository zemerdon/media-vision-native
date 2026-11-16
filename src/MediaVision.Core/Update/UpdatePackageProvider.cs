using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using NLog;

namespace MediaVision.Core.Update
{
    public interface IUpdatePackageProvider
    {
        UpdatePackage GetLatestUpdate(string branch, Version currentVersion);
        List<UpdatePackage> GetRecentUpdates(string branch, Version currentVersion, Version previousVersion = null);
    }

    public class UpdatePackageProvider : IUpdatePackageProvider
    {
        private readonly IMediaVisionGitHubReleaseSource _releaseSource;
        private readonly IMediaVisionReleaseManifestValidator _manifestValidator;
        private readonly IMediaVisionReleaseArtifactSelector _artifactSelector;
        private readonly IMediaVisionReleaseChannelMapper _channelMapper;
        private readonly Logger _logger;

        public UpdatePackageProvider(
            IMediaVisionGitHubReleaseSource releaseSource,
            IMediaVisionReleaseManifestValidator manifestValidator,
            IMediaVisionReleaseArtifactSelector artifactSelector,
            IMediaVisionReleaseChannelMapper channelMapper,
            Logger logger)
        {
            _releaseSource = releaseSource;
            _manifestValidator = manifestValidator;
            _artifactSelector = artifactSelector;
            _channelMapper = channelMapper;
            _logger = logger;
        }

        public UpdatePackage GetLatestUpdate(string branch, Version currentVersion)
        {
            return GetPackages(branch)
                .Where(package => package.Version > currentVersion)
                .OrderByDescending(package => package.Version)
                .FirstOrDefault();
        }

        public List<UpdatePackage> GetRecentUpdates(
            string branch,
            Version currentVersion,
            Version previousVersion)
        {
            return GetPackages(branch)
                .OrderByDescending(package => package.Version)
                .Take(20)
                .ToList();
        }

        private List<UpdatePackage> GetPackages(string branch)
        {
            var channel = _channelMapper.GetChannel(branch);
            var packages = new List<UpdatePackage>();

            // A single update check must not download every historical
            // release manifest through GitHub's anonymous asset API.
            // Stable releases are not prereleases; Develop/Beta/Nightly
            // releases are prereleases. Keep the most recent 20 of the
            // appropriate type, then verify each individual manifest's
            // explicit channel as before (never infer it from the tag).
            var prereleaseChannel =
                !string.Equals(channel, "stable", StringComparison.OrdinalIgnoreCase);
            var releases = (_releaseSource.GetReleases() ?? new List<MediaVisionGitHubRelease>())
                .Where(release =>
                    release != null &&
                    !release.Draft &&
                    release.Prerelease == prereleaseChannel)
                .OrderByDescending(release => release.PublishedAt)
                .Take(20);

            foreach (var release in releases)
            {
                MediaVisionReleaseManifest manifest;

                try
                {
                    manifest = _releaseSource.GetManifest(release);
                }
                catch (Exception ex)
                {
                    _logger.Warn(
                        ex,
                        "Unable to load Media Vision release manifest for {0}",
                        release.TagName);
                    continue;
                }

                if (manifest == null)
                {
                    continue;
                }

                if (!_manifestValidator.IsValid(
                        manifest,
                        MediaVisionGitHubReleaseSource.OfficialRepository,
                        out var reason))
                {
                    _logger.Warn(
                        "Ignoring invalid Media Vision release manifest for {0}: {1}",
                        release.TagName,
                        reason);
                    continue;
                }

                if (!string.Equals(
                        manifest.Release.Channel,
                        channel,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!string.Equals(
                        manifest.Release.Tag,
                        release.TagName,
                        StringComparison.Ordinal))
                {
                    _logger.Warn(
                        "Ignoring Media Vision release {0}: manifest tag is {1}",
                        release.TagName,
                        manifest.Release.Tag);
                    continue;
                }

                if (!string.Equals(
                        manifest.Release.NotesUrl,
                        release.HtmlUrl,
                        StringComparison.OrdinalIgnoreCase))
                {
                    _logger.Warn(
                        "Ignoring Media Vision release {0}: release-notes URL does not match GitHub release",
                        release.TagName);
                    continue;
                }

                var artifact = _artifactSelector.SelectApplicationArtifact(manifest);

                if (artifact == null)
                {
                    _logger.Debug(
                        "Media Vision release {0} does not publish an application artifact for this runtime",
                        release.TagName);
                    continue;
                }

                var releaseAsset = release.Assets?
                    .SingleOrDefault(asset =>
                        string.Equals(
                            asset.Name,
                            artifact.FileName,
                            StringComparison.OrdinalIgnoreCase));

                if (!AssetMatchesManifest(releaseAsset, artifact))
                {
                    _logger.Warn(
                        "Ignoring Media Vision release {0}: GitHub asset metadata does not match manifest for {1}",
                        release.TagName,
                        artifact.FileName);
                    continue;
                }

                if (!Version.TryParse(manifest.Release.Version, out var version))
                {
                    continue;
                }

                version = NormalizeReleaseVersion(version);

                var container = manifest.Containers?
                    .SingleOrDefault(item =>
                        string.Equals(
                            item.Component,
                            "app",
                            StringComparison.OrdinalIgnoreCase));

                packages.Add(new UpdatePackage
                {
                    Version = version,
                    ReleaseDate = manifest.Release.PublishedAt,
                    FileName = artifact.FileName,
                    FileSize = releaseAsset.Size,
                    Url = releaseAsset.BrowserDownloadUrl,
                    GitHubAssetId = releaseAsset.Id,
                    Hash = artifact.Sha256,
                    Branch = channel,
                    ReleaseNotesUrl = manifest.Release.NotesUrl,
                    ReleaseNotes = release.Body,
                    Changes = ParseChanges(release.Body),
                    ContainerImage = container?.Image,
                    ContainerTag = container?.Tag,
                    ContainerDigest = container?.Digest
                });
            }

            return packages
                .GroupBy(package => package.Version)
                .Select(group => group.First())
                .ToList();
        }

        private static Version NormalizeReleaseVersion(Version version)
        {
            return version.Revision < 0
                ? new Version(version.Major, version.Minor, version.Build, 0)
                : version;
        }

        private static UpdateChanges ParseChanges(string body)
        {
            if (body.IsNullOrWhiteSpace())
            {
                return null;
            }

            var changes = new UpdateChanges();
            List<string> current = null;

            foreach (var rawLine in body.Replace("\r", string.Empty).Split('\n'))
            {
                var line = rawLine.Trim();

                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    var heading = line.TrimStart('#').Trim().ToLowerInvariant();

                    current = heading switch
                    {
                        "new" or "added" or "what's new" or "whats new" or
                        "features" => changes.New,
                        "fixed" or "fixes" or "bug fixes" or "bugfixes" =>
                            changes.Fixed,
                        _ => null
                    };

                    continue;
                }

                if (current == null ||
                    (!line.StartsWith("- ", StringComparison.Ordinal) &&
                     !line.StartsWith("* ", StringComparison.Ordinal)))
                {
                    continue;
                }

                var change = line.Substring(2).Trim();

                if (change.IsNotNullOrWhiteSpace())
                {
                    current.Add(change);
                }
            }

            return changes.New.Count > 0 || changes.Fixed.Count > 0
                ? changes
                : null;
        }

        private static bool AssetMatchesManifest(
            MediaVisionGitHubReleaseAsset releaseAsset,
            MediaVisionReleaseArtifact artifact)
        {
            if (releaseAsset == null ||
                releaseAsset.Size != artifact.Size ||
                !string.Equals(
                    releaseAsset.BrowserDownloadUrl,
                    artifact.Url,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (releaseAsset.Digest == null)
            {
                return true;
            }

            return string.Equals(
                releaseAsset.Digest,
                $"sha256:{artifact.Sha256}",
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
