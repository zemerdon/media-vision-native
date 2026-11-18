using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieDownloadConfigResource : RestResource
    {
        public bool EnableCompletedDownloadHandling { get; set; }
        public bool CopyUsingHardlinks { get; set; }
        public bool AutoRedownloadFailed { get; set; }
        public bool AutoRedownloadFailedFromInteractiveSearch { get; set; }
    }
}
