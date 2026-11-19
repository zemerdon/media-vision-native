using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.DownloadClients
{
    public class MovieDownloadConfig : ModelBase
    {
        public static MovieDownloadConfig Default => new()
        {
            EnableCompletedDownloadHandling = true,
            CopyUsingHardlinks = true,
            AutoRedownloadFailed = true,
            AutoRedownloadFailedFromInteractiveSearch = true
        };

        public bool EnableCompletedDownloadHandling { get; set; }
        public bool CopyUsingHardlinks { get; set; }
        public bool AutoRedownloadFailed { get; set; }
        public bool AutoRedownloadFailedFromInteractiveSearch { get; set; }
    }
}
