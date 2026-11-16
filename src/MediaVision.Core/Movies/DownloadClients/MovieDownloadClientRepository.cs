using System;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadClientRepository : IProviderRepository<MovieDownloadClientDefinition>
    {
    }

    public class MovieDownloadClientRepository : ProviderRepository<MovieDownloadClientDefinition>, IMovieDownloadClientRepository
    {
        protected override Type ResolveConfigType(MovieDownloadClientDefinition definition)
        {
            return MediaVision.Core.Movies.MovieProviderLegacySettings.ResolveContract(
                definition.Implementation,
                definition.ConfigContract,
                base.ResolveConfigType(definition));
        }

        protected override string NormalizeSettingsJson(MovieDownloadClientDefinition definition, string json)
        {
            return MediaVision.Core.Movies.MovieProviderLegacySettings.NormalizeJson(definition.Implementation, json);
        }

        public MovieDownloadClientRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
