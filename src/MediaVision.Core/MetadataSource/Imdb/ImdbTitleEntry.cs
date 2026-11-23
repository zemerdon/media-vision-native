using System.Collections.Generic;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbTitleEntry
    {
        public long Tconst { get; set; }
        public string TitleType { get; set; }
        public string PrimaryTitle { get; set; }
        public string OriginalTitle { get; set; }
        public int StartYear { get; set; }
        public int EndYear { get; set; }
        public int RuntimeMinutes { get; set; }
        public List<string> Genres { get; set; } = new List<string>();

        // Present only when the API is queried for Movie selection details.
        public double? Rating { get; set; }
        public List<string> Actors { get; set; } = new List<string>();
    }
}
