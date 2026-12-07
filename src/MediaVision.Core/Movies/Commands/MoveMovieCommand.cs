using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Commands
{
    public class MoveMovieCommand : Command
    {
        public int MovieId { get; set; }
        public int DestinationRootFolderId { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;
        public override bool IsLongRunning => true;
        public override string CompletionMessage => "Movie moved successfully";
    }
}
