using System.Collections.Generic;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class SeriesImdbIdentityCohort
    {
        public bool Complete { get; set; }
        public List<ImdbTitleEntry> Candidates { get; set; } = new List<ImdbTitleEntry>();
        public long IndexedSeries { get; set; }
        public long IndexedAliases { get; set; }
        public string GenerationId { get; set; }
        public string Reason { get; set; }
    }
}
