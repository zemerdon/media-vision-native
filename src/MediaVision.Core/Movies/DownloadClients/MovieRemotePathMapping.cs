using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.DownloadClients
{
    public class MovieRemotePathMapping : ModelBase
    {
        public string Host { get; set; }
        public string RemotePath { get; set; }
        public string LocalPath { get; set; }
    }
}
