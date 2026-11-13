using System.Collections.Generic;
using MediaVision.Common.Messaging;

namespace MediaVision.Core.Tv.Events
{
    public class SeriesBulkEditedEvent : IEvent
    {
        public List<Series> Series { get; private set; }

        public SeriesBulkEditedEvent(List<Series> series)
        {
            Series = series;
        }
    }
}
