using System.Collections.Generic;
using MediaVision.Common.Messaging;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MediaFiles.Events
{
    public class MovieRenamedEvent : IEvent
    {
        public Movie Movie { get; }
        public List<RenamedMovieFile> RenamedFiles { get; }

        public MovieRenamedEvent(Movie movie, List<RenamedMovieFile> renamedFiles)
        {
            Movie = movie;
            RenamedFiles = renamedFiles;
        }
    }
}
