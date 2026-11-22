using System.Collections.Generic;
using MediaVision.Common.Messaging;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MediaFiles.Events
{
    public class MovieScannedEvent : IEvent
    {
        public Movie Movie { get; }
        public List<MovieFile> MovieFiles { get; }

        public MovieScannedEvent(Movie movie, List<MovieFile> movieFiles)
        {
            Movie = movie;
            MovieFiles = movieFiles;
        }
    }
}
