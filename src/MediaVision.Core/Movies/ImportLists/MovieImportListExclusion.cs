using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.ImportLists;

public class MovieImportListExclusion : ModelBase
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
}
