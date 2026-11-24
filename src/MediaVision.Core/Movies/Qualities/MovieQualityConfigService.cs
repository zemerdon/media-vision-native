namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieQualityConfigService
    {
        MovieQualityConfig GetConfig();
        void Save(MovieQualityConfig config);
    }

    public class MovieQualityConfigService : IMovieQualityConfigService
    {
        private readonly IMovieQualityConfigRepository _repository;

        public MovieQualityConfigService(IMovieQualityConfigRepository repository)
        {
            _repository = repository;
        }

        public MovieQualityConfig GetConfig()
        {
            var config = _repository.SingleOrDefault();

            if (config == null)
            {
                lock (_repository)
                {
                    config = _repository.SingleOrDefault();

                    if (config == null)
                    {
                        _repository.Insert(MovieQualityConfig.Default);
                        config = _repository.Single();
                    }
                }
            }

            return config;
        }

        public void Save(MovieQualityConfig config)
        {
            _repository.Upsert(config);
        }
    }
}
