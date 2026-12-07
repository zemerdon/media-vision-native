using System.Collections.Generic;

namespace MediaVision.Core.DataAugmentation.Scene
{
    public class ServicesProvider : ISceneMappingProvider
    {
        private readonly ISceneMappingProxy _sceneMappingProxy;

        public ServicesProvider(ISceneMappingProxy sceneMappingProxy)
        {
            _sceneMappingProxy = sceneMappingProxy;
        }

        public List<SceneMapping> GetSceneMappings()
        {
            // This optional first-party endpoint is not configured by default.
            // Do not attempt the safety-placeholder localhost:1 service URL.
            if (string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("MEDIA_VISION_SERVICES_API_URL")))
            {
                return null;
            }

            return _sceneMappingProxy.Fetch();
        }
    }
}
