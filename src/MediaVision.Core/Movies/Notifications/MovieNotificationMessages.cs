using System.Collections.Generic;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Notifications
{
    public class MovieGrabMessage
    {
        public RemoteMovie RemoteMovie { get; set; }
        public string DownloadClientType { get; set; }
        public string DownloadClientName { get; set; }
        public string DownloadId { get; set; }
    }

    public class MovieDownloadMessage
    {
        public Movie Movie { get; set; }
        public RemoteMovie RemoteMovie { get; set; }
        public MovieFile MovieFile { get; set; }
        public MovieTrackedDownload TrackedDownload { get; set; }
        public bool IsUpgrade { get; set; }
    }

    public class MovieDeleteMessage
    {
        public Movie Movie { get; set; }
        public bool DeletedFiles { get; set; }
    }

    public class MovieFileDeleteMessage
    {
        public Movie Movie { get; set; }
        public MovieFile MovieFile { get; set; }
        public DeleteMediaFileReason Reason { get; set; }
    }

    public class MovieRenameMessage
    {
        public Movie Movie { get; set; }
        public List<RenamedMovieFile> RenamedFiles { get; set; }
    }
}
