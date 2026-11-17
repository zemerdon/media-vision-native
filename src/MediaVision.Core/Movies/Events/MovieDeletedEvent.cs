using MediaVision.Common.Messaging;

namespace MediaVision.Core.Movies.Events
{
    public class MovieDeletedEvent : IEvent
    {
        public Movie Movie { get; }
        public bool DeleteFiles { get; }

        public MovieDeletedEvent(Movie movie, bool deleteFiles)
        {
            Movie = movie;
            DeleteFiles = deleteFiles;
        }
    }
}
