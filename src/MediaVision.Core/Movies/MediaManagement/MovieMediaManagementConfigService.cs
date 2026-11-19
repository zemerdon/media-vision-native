namespace MediaVision.Core.Movies.MediaManagement
{
    public interface IMovieMediaManagementConfigService
    {
        MovieMediaManagementConfig GetConfig();
        void Save(MovieMediaManagementConfig config);
    }

    public class MovieMediaManagementConfigService : IMovieMediaManagementConfigService
    {
        private readonly IMovieMediaManagementConfigRepository _repository;

        public MovieMediaManagementConfigService(
            IMovieMediaManagementConfigRepository repository)
        {
            _repository = repository;
        }

        public MovieMediaManagementConfig GetConfig()
        {
            var config = _repository.SingleOrDefault();

            if (config == null)
            {
                lock (_repository)
                {
                    config = _repository.SingleOrDefault();

                    if (config == null)
                    {
                        _repository.Insert(MovieMediaManagementConfig.Default);
                        config = _repository.Single();
                    }
                }
            }

            return config;
        }

        public void Save(MovieMediaManagementConfig config)
        {
            _repository.Upsert(config);
        }
    }
}
