using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionReleaseManifestValidator
    {
        bool IsValid(MediaVisionReleaseManifest manifest, string expectedRepository, out string reason);
    }

    public class MediaVisionReleaseManifestValidator : IMediaVisionReleaseManifestValidator
    {
        private static readonly Regex Sha256Regex = new("^[0-9a-f]{64}$", RegexOptions.Compiled);
        private static readonly Regex CommitRegex = new("^[0-9a-f]{40}$", RegexOptions.Compiled);
        private static readonly Regex ChannelRegex = new("^[a-z][a-z0-9-]*$", RegexOptions.Compiled);
        private static readonly Regex ContainerImageRegex = new(
            @"^ghcr\.io/[a-z0-9_.-]+/[a-z0-9_.-]+$",
            RegexOptions.Compiled);
        private static readonly Regex ContainerDigestRegex = new(
            "^sha256:[0-9a-f]{64}$",
            RegexOptions.Compiled);
        private static readonly Regex ContainerTagRegex = new(
            "^[A-Za-z0-9_.-]+$",
            RegexOptions.Compiled);

        public bool IsValid(MediaVisionReleaseManifest manifest, string expectedRepository, out string reason)
        {
            if (manifest == null)
            {
                reason = "Manifest is missing.";
                return false;
            }

            if (manifest.SchemaVersion != 1)
            {
                reason = $"Unsupported manifest schema version: {manifest.SchemaVersion}.";
                return false;
            }

            if (!string.Equals(manifest.Product, "Media Vision", StringComparison.Ordinal))
            {
                reason = "Manifest product is not Media Vision.";
                return false;
            }

            if (!string.Equals(manifest.Repository, expectedRepository, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Manifest repository does not match the official Media Vision repository.";
                return false;
            }

            if (manifest.Release == null)
            {
                reason = "Manifest release metadata is missing.";
                return false;
            }

            if (!Version.TryParse(manifest.Release.Version, out _))
            {
                reason = "Manifest release version is invalid.";
                return false;
            }

            if (!string.Equals(manifest.Release.Tag, $"v{manifest.Release.Version}", StringComparison.Ordinal))
            {
                reason = "Manifest tag does not match its version.";
                return false;
            }

            if (manifest.Release.Channel.IsNullOrWhiteSpace() ||
                !ChannelRegex.IsMatch(manifest.Release.Channel))
            {
                reason = "Manifest release channel is invalid.";
                return false;
            }

            if (manifest.Release.Commit.IsNullOrWhiteSpace() ||
                !CommitRegex.IsMatch(manifest.Release.Commit))
            {
                reason = "Manifest commit is invalid.";
                return false;
            }

            if (!IsOfficialGitHubUrl(manifest.Release.NotesUrl, expectedRepository, manifest.Release.Tag))
            {
                reason = "Manifest release-notes URL is outside the official Media Vision release.";
                return false;
            }

            if (manifest.Artifacts == null || manifest.Artifacts.Count == 0)
            {
                reason = "Manifest does not contain release artifacts.";
                return false;
            }

            var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var artifact in manifest.Artifacts)
            {
                if (artifact == null ||
                    artifact.Component.IsNullOrWhiteSpace() ||
                    artifact.Runtime.IsNullOrWhiteSpace() ||
                    artifact.FileName.IsNullOrWhiteSpace())
                {
                    reason = "Manifest contains an incomplete release artifact.";
                    return false;
                }

                if (artifact.Size <= 0)
                {
                    reason = $"Artifact '{artifact.FileName}' has an invalid size.";
                    return false;
                }

                if (artifact.Sha256.IsNullOrWhiteSpace() ||
                    !Sha256Regex.IsMatch(artifact.Sha256))
                {
                    reason = $"Artifact '{artifact.FileName}' has an invalid SHA-256.";
                    return false;
                }

                if (!IsOfficialGitHubUrl(artifact.Url, expectedRepository, manifest.Release.Tag, artifact.FileName))
                {
                    reason = $"Artifact '{artifact.FileName}' URL is outside the official Media Vision release.";
                    return false;
                }

                if (!identities.Add($"{artifact.Component}|{artifact.Runtime}"))
                {
                    reason = $"Manifest contains duplicate artifact identity '{artifact.Component}/{artifact.Runtime}'.";
                    return false;
                }

                if (!fileNames.Add(artifact.FileName))
                {
                    reason = $"Manifest contains duplicate artifact filename '{artifact.FileName}'.";
                    return false;
                }
            }

            var containerComponents =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var container in
                     manifest.Containers ?? new List<MediaVisionReleaseContainer>())
            {
                if (container == null ||
                    container.Component.IsNullOrWhiteSpace() ||
                    container.Image.IsNullOrWhiteSpace() ||
                    container.Tag.IsNullOrWhiteSpace() ||
                    container.Digest.IsNullOrWhiteSpace())
                {
                    reason = "Manifest contains an incomplete container definition.";
                    return false;
                }

                if (!containerComponents.Add(container.Component))
                {
                    reason =
                        $"Manifest contains duplicate container component '{container.Component}'.";
                    return false;
                }

                if (!ContainerImageRegex.IsMatch(container.Image))
                {
                    reason =
                        $"Container '{container.Component}' has an invalid GHCR image.";
                    return false;
                }

                if (!ContainerTagRegex.IsMatch(container.Tag))
                {
                    reason =
                        $"Container '{container.Component}' has an invalid tag.";
                    return false;
                }

                if (!ContainerDigestRegex.IsMatch(container.Digest))
                {
                    reason =
                        $"Container '{container.Component}' has an invalid digest.";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        private static bool IsOfficialGitHubUrl(string value, string repository, string tag, string fileName = null)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var expectedPath = $"/{repository}/releases/";

            if (!uri.AbsolutePath.StartsWith(expectedPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (fileName == null)
            {
                return uri.AbsolutePath.Equals(
                    $"{expectedPath}tag/{Uri.EscapeDataString(tag)}",
                    StringComparison.OrdinalIgnoreCase);
            }

            return uri.AbsolutePath.Equals(
                $"{expectedPath}download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(fileName)}",
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
