using System;

namespace MediaVision.Core.Movies.ImportLists.Custom
{
    public class MovieCustomImportListResource
    {
        public string Title { get; set; }
        public int Year { get; set; }
        public int TmdbId { get; set; }
        public string ImdbId { get; set; }
        public DateTime? ReleaseDate { get; set; }
    }
}
