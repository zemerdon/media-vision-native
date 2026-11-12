using MediaVision.Common.Messaging;

namespace MediaVision.Core.MediaFiles.Events
{
    public class MovieFileDeletedEvent : IEvent
    {
        public MovieFile MovieFile { get; }
        public DeleteMediaFileReason Reason { get; }

        public MovieFileDeletedEvent(MovieFile movieFile, DeleteMediaFileReason reason)
        {
            MovieFile = movieFile;
            Reason = reason;
        }
    }
}
