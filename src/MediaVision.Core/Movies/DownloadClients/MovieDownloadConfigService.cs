namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadConfigService
    {
        MovieDownloadConfig GetConfig();
        void Save(MovieDownloadConfig config);
    }

    public class MovieDownloadConfigService : IMovieDownloadConfigService
    {
        private readonly IMovieDownloadConfigRepository _repository;

        public MovieDownloadConfigService(IMovieDownloadConfigRepository repository)
        {
            _repository = repository;
        }

        public MovieDownloadConfig GetConfig()
        {
            var config = _repository.SingleOrDefault();

            if (config == null)
            {
                lock (_repository)
                {
                    config = _repository.SingleOrDefault();

                    if (config == null)
                    {
                        _repository.Insert(MovieDownloadConfig.Default);
                        config = _repository.Single();
                    }
                }
            }

            return config;
        }

        public void Save(MovieDownloadConfig config)
        {
            _repository.Upsert(config);
        }
    }
}
