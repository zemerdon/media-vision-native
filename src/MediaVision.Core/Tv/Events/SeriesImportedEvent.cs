using System.Collections.Generic;
using MediaVision.Common.Messaging;

namespace MediaVision.Core.Tv.Events
{
    public class SeriesImportedEvent : IEvent
    {
        public List<int> SeriesIds { get; private set; }

        public SeriesImportedEvent(List<int> seriesIds)
        {
            SeriesIds = seriesIds;
        }
    }
}
