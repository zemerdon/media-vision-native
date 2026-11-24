using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.IndexerSearch
{
    public class MovieSearchCommand : Command
    {
        public List<int> MovieIds { get; set; }

        public override bool SendUpdatesToClient => true;

        public MovieSearchCommand()
        {
            MovieIds = new List<int>();
        }

        public MovieSearchCommand(int movieId)
        {
            MovieIds = new List<int> { movieId };
        }

        public MovieSearchCommand(List<int> movieIds)
        {
            MovieIds = movieIds ?? new List<int>();
        }
    }
}
