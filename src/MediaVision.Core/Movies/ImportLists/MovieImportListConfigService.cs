namespace MediaVision.Core.Movies.ImportLists;

public interface IMovieImportListConfigService
{
    MovieImportListConfig GetConfig();
    void Save(MovieImportListConfig config);
}

public class MovieImportListConfigService : IMovieImportListConfigService
{
    private readonly IMovieImportListConfigRepository _repository;

    public MovieImportListConfigService(
        IMovieImportListConfigRepository repository)
    {
        _repository = repository;
    }

    public MovieImportListConfig GetConfig()
    {
        var config = _repository.SingleOrDefault();

        if (config == null)
        {
            lock (_repository)
            {
                config = _repository.SingleOrDefault();

                if (config == null)
                {
                    _repository.Insert(MovieImportListConfig.Default);
                    config = _repository.Single();
                }
            }
        }

        return config;
    }

    public void Save(MovieImportListConfig config)
    {
        _repository.Upsert(config);
    }
}
