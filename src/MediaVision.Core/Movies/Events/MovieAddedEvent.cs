using MediaVision.Common.Messaging;

namespace MediaVision.Core.Movies.Events
{
    public class MovieAddedEvent : IEvent
    {
        public Movie Movie { get; }

        public MovieAddedEvent(Movie movie)
        {
            Movie = movie;
        }
    }
}
