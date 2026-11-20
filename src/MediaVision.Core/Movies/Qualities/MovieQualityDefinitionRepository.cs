using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Qualities;

public interface IMovieQualityDefinitionRepository :
    IBasicRepository<MovieQualityDefinition>
{
}

public class MovieQualityDefinitionRepository :
    BasicRepository<MovieQualityDefinition>,
    IMovieQualityDefinitionRepository
{
    protected override System.Collections.Generic.List<MovieQualityDefinition> Query(SqlBuilder builder)
    {
        var definitions = base.Query(builder);
        foreach (var definition in definitions)
        {
            if (definition.Quality != null)
            {
                definition.Quality = MovieQualityCatalog.FindById(definition.Quality.Id);
            }
        }

        return definitions;
    }

    public MovieQualityDefinitionRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }
}
