using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Indexers;

public interface IMovieIndexerConfigService
{
    MovieIndexerConfig GetConfig();
    void Save(MovieIndexerConfig config);
}

public class MovieIndexerConfigService : IMovieIndexerConfigService
{
    private readonly IMovieIndexerConfigRepository _repository;
    private readonly IEventAggregator _eventAggregator;

    public MovieIndexerConfigService(
        IMovieIndexerConfigRepository repository,
        IEventAggregator eventAggregator)
    {
        _repository = repository;
        _eventAggregator = eventAggregator;
    }

    public MovieIndexerConfig GetConfig()
    {
        var config = _repository.SingleOrDefault();

        if (config == null)
        {
            lock (_repository)
            {
                config = _repository.SingleOrDefault();

                if (config == null)
                {
                    _repository.Insert(MovieIndexerConfig.Default);
                    config = _repository.Single();
                }
            }
        }

        return config;
    }

    public void Save(MovieIndexerConfig config)
    {
        _repository.Upsert(config);
        _eventAggregator.PublishEvent(new MovieIndexerConfigSavedEvent());
    }
}
