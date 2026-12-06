using MediaVision.Common.Messaging;

namespace MediaVision.Core.Tv.Events
{
    public class SeriesEditedEvent : IEvent
    {
        public Series Series { get; private set; }
        public Series OldSeries { get; private set; }
        public bool EpisodesChanged { get; private set; }

        public SeriesEditedEvent(Series series, Series oldSeries, bool episodesChanged = false)
        {
            Series = series;
            OldSeries = oldSeries;
            EpisodesChanged = episodesChanged;
        }
    }
}
