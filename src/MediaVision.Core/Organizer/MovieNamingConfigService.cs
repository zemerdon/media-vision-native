namespace MediaVision.Core.Organizer
{
    public interface IMovieNamingConfigService
    {
        MovieNamingConfig GetConfig();
        void Save(MovieNamingConfig namingConfig);
    }

    public class MovieNamingConfigService : IMovieNamingConfigService
    {
        private readonly IMovieNamingConfigRepository _repository;

        public MovieNamingConfigService(IMovieNamingConfigRepository repository)
        {
            _repository = repository;
        }

        public MovieNamingConfig GetConfig()
        {
            var config = _repository.SingleOrDefault();

            if (config == null)
            {
                lock (_repository)
                {
                    config = _repository.SingleOrDefault();

                    if (config == null)
                    {
                        _repository.Insert(MovieNamingConfig.Default);
                        config = _repository.Single();
                    }
                }
            }

            return config;
        }

        public void Save(MovieNamingConfig namingConfig)
        {
            _repository.Upsert(namingConfig);
        }
    }
}
