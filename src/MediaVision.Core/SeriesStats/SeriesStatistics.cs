using System;
using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.SeriesStats
{
    public class SeriesStatistics : ResultSet
    {
        public int SeriesId { get; set; }
        public DateTime? NextAiring { get; set; }
        public DateTime? PreviousAiring { get; set; }
        public DateTime? LastAired { get; set; }
        public int EpisodeFileCount { get; set; }
        public int EpisodeCount { get; set; }
        public int TotalEpisodeCount { get; set; }
        public int MonitoredEpisodeCount { get; set; }
        public long SizeOnDisk { get; set; }
        public List<string> ReleaseGroups { get; set; }
        public List<ReleaseType> ReleaseTypes { get; set; }
        public List<Quality> EpisodeFileQualities { get; set; }
        public List<SeasonStatistics> SeasonStatistics { get; set; }
    }
}
