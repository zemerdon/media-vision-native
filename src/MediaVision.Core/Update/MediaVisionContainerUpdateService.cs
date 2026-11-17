using System;
using System.Text.RegularExpressions;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Common.Serializer;
using NLog;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionContainerUpdateService
    {
        bool IsManaged { get; }
        void RequestUpdate(UpdatePackage updatePackage);
    }

    public class MediaVisionContainerUpdateService : IMediaVisionContainerUpdateService
    {
        public const string OfficialImage = "ghcr.io/zemerdon/media-vision";

        private static readonly Regex DigestRegex = new(
            "^sha256:[0-9a-f]{64}$",
            RegexOptions.Compiled);

        private readonly IRuntimeInfo _runtimeInfo;
        private readonly IDiskProvider _diskProvider;
        private readonly IHttpClient _httpClient;
        private readonly Logger _logger;

        public MediaVisionContainerUpdateService(
            IRuntimeInfo runtimeInfo,
            IDiskProvider diskProvider,
            IHttpClient httpClient,
            Logger logger)
        {
            _runtimeInfo = runtimeInfo;
            _diskProvider = diskProvider;
            _httpClient = httpClient;
            _logger = logger;
        }

        public bool IsManaged =>
            _runtimeInfo.IsContainerized &&
            GetEnvironmentValue("MEDIA_VISION_UPDATE_AGENT_URL").IsNotNullOrWhiteSpace() &&
            GetEnvironmentValue("MEDIA_VISION_UPDATE_AGENT_KEY_FILE").IsNotNullOrWhiteSpace();

        public void RequestUpdate(UpdatePackage updatePackage)
        {
            if (!IsManaged)
            {
                throw new UpdateFailedException(
                    "Managed container updater is not configured for this Media Vision instance.");
            }

            if (updatePackage == null)
            {
                throw new ArgumentNullException(nameof(updatePackage));
            }

            if (!string.Equals(
                    updatePackage.ContainerImage,
                    OfficialImage,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateFailedException(
                    "Release {0} does not provide the official Media Vision end-user container image.",
                    updatePackage.Version);
            }

            if (updatePackage.ContainerDigest.IsNullOrWhiteSpace() ||
                !DigestRegex.IsMatch(updatePackage.ContainerDigest))
            {
                throw new UpdateFailedException(
                    "Release {0} does not provide a valid immutable Media Vision container digest.",
                    updatePackage.Version);
            }

            var agentUrl = GetEnvironmentValue("MEDIA_VISION_UPDATE_AGENT_URL");
            var keyFile = GetEnvironmentValue("MEDIA_VISION_UPDATE_AGENT_KEY_FILE");

            if (!_diskProvider.FileExists(keyFile))
            {
                throw new UpdateFailedException(
                    "Media Vision container updater credential is unavailable.");
            }

            var key = _diskProvider.ReadAllText(keyFile)?.Trim();

            if (key.IsNullOrWhiteSpace())
            {
                throw new UpdateFailedException(
                    "Media Vision container updater credential is empty.");
            }

            var request = new HttpRequestBuilder(agentUrl)
                .Post()
                .SetHeader("Authorization", $"Bearer {key}")
                .Build();

            request.Headers.ContentType = "application/json";
            request.SetContent(new MediaVisionContainerUpdateRequest
            {
                Version = updatePackage.Version.ToString(),
                Image = updatePackage.ContainerImage,
                Tag = updatePackage.ContainerTag,
                Digest = updatePackage.ContainerDigest
            }.ToJson());
            request.ContentSummary =
                $"Media Vision container update request for {updatePackage.Version}";

            try
            {
                _httpClient.Post(request);
                _logger.ProgressInfo(
                    "Container update {0} was accepted by the Media Vision host updater.",
                    updatePackage.Version);
            }
            catch (HttpException ex)
            {
                throw new UpdateFailedException(
                    "Media Vision host updater rejected or could not accept the container update request.",
                    ex);
            }
        }

        private static string GetEnvironmentValue(string key)
        {
            return Environment.GetEnvironmentVariable(key);
        }

        private sealed class MediaVisionContainerUpdateRequest
        {
            public string Version { get; set; }
            public string Image { get; set; }
            public string Tag { get; set; }
            public string Digest { get; set; }
        }
    }
}
