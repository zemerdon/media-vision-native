using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies;

public class MovieMetadataConfigResource : RestResource
{
    public string CertificationCountry { get; set; }
}
