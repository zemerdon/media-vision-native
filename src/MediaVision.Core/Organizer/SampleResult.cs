using System.Collections.Generic;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Tv;

namespace MediaVision.Core.Organizer
{
    public class SampleResult
    {
        public string FileName { get; set; }
        public Series Series { get; set; }
        public List<Episode> Episodes { get; set; }
        public EpisodeFile EpisodeFile { get; set; }
    }
}
