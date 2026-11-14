using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.Metadata
{
    public interface IMovieMetadataFactory :
        IProviderFactory<IMovieMetadata, MovieMetadataDefinition>
    {
        List<IMovieMetadata> Enabled();
    }

    public class MovieMetadataFactory :
        ProviderFactory<IMovieMetadata, MovieMetadataDefinition>,
        IMovieMetadataFactory
    {
        private readonly IMovieMetadataRepository _providerRepository;

        public MovieMetadataFactory(
            IMovieMetadataRepository providerRepository,
            IEnumerable<IMovieMetadata> providers,
            IServiceProvider container,
            IEventAggregator eventAggregator,
            Logger logger)
            : base(
                providerRepository,
                providers,
                container,
                eventAggregator,
                logger)
        {
            _providerRepository = providerRepository;
        }

        protected override void InitializeProviders()
        {
            var definitions = _providers
                .Select(provider => new MovieMetadataDefinition
                {
                    Enable = false,
                    Name = provider.Name,
                    Implementation = provider.GetType().Name,
                    ConfigContract = provider.ConfigContract.Name,
                    Settings =
                        (IProviderConfig)Activator.CreateInstance(
                            provider.ConfigContract),
                    Tags = []
                })
                .ToList();

            var currentProviders = All();
            var newProviders = definitions
                .Where(definition =>
                    currentProviders.All(current =>
                        current.Implementation != definition.Implementation))
                .ToList();

            if (newProviders.Any())
            {
                _providerRepository.InsertMany(newProviders);
            }
        }

        public List<IMovieMetadata> Enabled()
        {
            return GetAvailableProviders()
                .Where(provider =>
                    ((MovieMetadataDefinition)provider.Definition).Enable)
                .ToList();
        }

        public override void SetProviderCharacteristics(
            IMovieMetadata provider,
            MovieMetadataDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);
            definition.Tags = [];
        }
    }
}
