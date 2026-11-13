using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Metadata;

public class MovieMetadataConfig : ModelBase
{
    public static MovieMetadataConfig Default => new()
    {
        CertificationCountry = MovieCertificationCountries.Default
    };

    public string CertificationCountry { get; set; }
}
