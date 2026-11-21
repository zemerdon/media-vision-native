using System;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListItem : ModelBase
    {
        public int MovieImportListId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public int TmdbId { get; set; }
        public string ImdbId { get; set; }
        public DateTime? ReleaseDate { get; set; }
    }
}
