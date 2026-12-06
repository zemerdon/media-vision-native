using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies;

public class MovieImportListExclusionResource : RestResource
{
    public string ImdbId { get; set; }
    public int TmdbId { get; set; }
    public string Title { get; set; }
    public int Year { get; set; }
}
