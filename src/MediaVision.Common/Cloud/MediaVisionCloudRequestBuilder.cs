using System;
using MediaVision.Common.Http;

namespace MediaVision.Common.Cloud
{
    public interface IMediaVisionCloudRequestBuilder
    {
        IHttpRequestBuilderFactory Services { get; }
        IHttpRequestBuilderFactory SkyHookTvdb { get; }
    }

    public class MediaVisionCloudRequestBuilder : IMediaVisionCloudRequestBuilder
    {
        public MediaVisionCloudRequestBuilder()
        {
            // First-party optional services require an explicitly configured
            // Media Vision endpoint; never fall back to inherited upstream
            // Optional Media Vision services for scene mappings, daily series or OAuth.
            var servicesBase = Environment.GetEnvironmentVariable("MEDIA_VISION_SERVICES_API_URL");
            Services = new HttpRequestBuilder(
                string.IsNullOrWhiteSpace(servicesBase) ? "http://127.0.0.1:1/" : servicesBase.TrimEnd('/') + "/")
                .CreateFactory();

            SkyHookTvdb = new HttpRequestBuilder("https://skyhook.sonarr.tv/v1/tvdb/{route}/{language}/")
                .SetSegment("language", "en")
                .CreateFactory();
        }

        public IHttpRequestBuilderFactory Services { get; }
        public IHttpRequestBuilderFactory SkyHookTvdb { get; }
    }
}
