using System;
using MediaVision.Common.Messaging;

namespace MediaVision.Core.Indexers.Recovery
{
    public sealed class RssGapDetectedEvent : IEvent
    {
        public RssGapDetectedEvent(bool movie, int indexerId, string indexerName, DateTime gapStartUtc, DateTime gapEndUtc)
        {
            Movie = movie;
            IndexerId = indexerId;
            IndexerName = indexerName;
            GapStartUtc = gapStartUtc;
            GapEndUtc = gapEndUtc;
        }

        public bool Movie { get; }
        public int IndexerId { get; }
        public string IndexerName { get; }
        public DateTime GapStartUtc { get; }
        public DateTime GapEndUtc { get; }
    }
}
