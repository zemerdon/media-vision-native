namespace MediaVision.Core.Movies.Metadata;

public interface IMovieMetadataConfigService
{
    MovieMetadataConfig GetConfig();
    void Save(MovieMetadataConfig config);
}

public class MovieMetadataConfigService : IMovieMetadataConfigService
{
    private readonly IMovieMetadataConfigRepository _repository;

    public MovieMetadataConfigService(IMovieMetadataConfigRepository repository)
    {
        _repository = repository;
    }

    public MovieMetadataConfig GetConfig()
    {
        var config = _repository.SingleOrDefault();

        if (config == null)
        {
            lock (_repository)
            {
                config = _repository.SingleOrDefault();

                if (config == null)
                {
                    _repository.Insert(MovieMetadataConfig.Default);
                    config = _repository.Single();
                }
            }
        }

        config.CertificationCountry = MovieCertificationCountries.Normalize(
            config.CertificationCountry);

        return config;
    }

    public void Save(MovieMetadataConfig config)
    {
        config.CertificationCountry = MovieCertificationCountries.Normalize(
            config.CertificationCountry);
        _repository.Upsert(config);
    }
}
