using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.MediaFiles.Commands
{
    public class RescanMovieCommand : Command
    {
        public int? MovieId { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;

        public RescanMovieCommand()
        {
        }

        public RescanMovieCommand(int movieId)
        {
            MovieId = movieId;
        }
    }
}
