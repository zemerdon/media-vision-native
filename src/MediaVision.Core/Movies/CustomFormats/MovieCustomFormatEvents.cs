using MediaVision.Common.Messaging;

namespace MediaVision.Core.Movies.CustomFormats
{
    public class MovieCustomFormatAddedEvent : IEvent
    {
        public MovieCustomFormatAddedEvent(MovieCustomFormat customFormat)
        {
            CustomFormat = customFormat;
        }

        public MovieCustomFormat CustomFormat { get; }
    }

    public class MovieCustomFormatDeletedEvent : IEvent
    {
        public MovieCustomFormatDeletedEvent(MovieCustomFormat customFormat)
        {
            CustomFormat = customFormat;
        }

        public MovieCustomFormat CustomFormat { get; }
    }
}
