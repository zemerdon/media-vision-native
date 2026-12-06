using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies;

public class MovieImportListConfigResource : RestResource
{
    public int CleanLibraryLevel { get; set; }
}
