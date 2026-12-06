using System;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieIndexerRepository : IProviderRepository<MovieIndexerDefinition>
    {
        MovieIndexerDefinition FindByName(string name);
    }

    public class MovieIndexerRepository : ProviderRepository<MovieIndexerDefinition>, IMovieIndexerRepository
    {
        protected override Type ResolveConfigType(MovieIndexerDefinition definition)
        {
            return MediaVision.Core.Movies.MovieProviderLegacySettings.ResolveContract(
                definition.Implementation,
                definition.ConfigContract,
                base.ResolveConfigType(definition));
        }

        protected override string NormalizeSettingsJson(MovieIndexerDefinition definition, string json)
        {
            return MediaVision.Core.Movies.MovieProviderLegacySettings.NormalizeJson(definition.Implementation, json);
        }

        public MovieIndexerRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public MovieIndexerDefinition FindByName(string name)
        {
            return Query(indexer => indexer.Name == name).SingleOrDefault();
        }
    }
}
