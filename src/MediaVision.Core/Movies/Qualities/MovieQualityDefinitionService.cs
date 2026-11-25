using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Qualities.Commands;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Movies.Qualities;

public interface IMovieQualityDefinitionService
{
    void Update(MovieQualityDefinition qualityDefinition);
    void UpdateMany(List<MovieQualityDefinition> qualityDefinitions);
    List<MovieQualityDefinition> All();
    MovieQualityDefinition GetById(int id);
    MovieQualityDefinition Get(Quality quality);
}

public class MovieQualityDefinitionService :
    IMovieQualityDefinitionService,
    IHandle<ApplicationStartedEvent>,
    IExecute<ResetMovieQualityDefinitionsCommand>
{
    private readonly IMovieQualityDefinitionRepository _repository;
    private readonly IMovieQualityProfileService _profileService;
    private readonly Logger _logger;

    public MovieQualityDefinitionService(
        IMovieQualityDefinitionRepository repository,
        IMovieQualityProfileService profileService,
        Logger logger)
    {
        _repository = repository;
        _profileService = profileService;
        _logger = logger;
    }

    public void Update(MovieQualityDefinition qualityDefinition)
    {
        _repository.Update(qualityDefinition);
    }

    public void UpdateMany(List<MovieQualityDefinition> qualityDefinitions)
    {
        _repository.UpdateMany(qualityDefinitions);
    }

    public List<MovieQualityDefinition> All()
    {
        return _repository.All()
            .Select(WithPresentationMetadata)
            .OrderBy(definition => definition.Weight)
            .ToList();
    }

    public MovieQualityDefinition GetById(int id)
    {
        return WithPresentationMetadata(_repository.Get(id));
    }

    public MovieQualityDefinition Get(Quality quality)
    {
        return All().Single(definition => definition.Quality == quality);
    }

    public void Handle(ApplicationStartedEvent message)
    {
        InsertMissingDefinitions();
    }

    public void Execute(ResetMovieQualityDefinitionsCommand message)
    {
        var definitions = All();

        foreach (var definition in definitions)
        {
            var defaults = GetDefaultDefinition(definition.Quality);
            definition.MinSize = defaults.MinSize;
            definition.MaxSize = defaults.MaxSize;
            definition.PreferredSize = defaults.PreferredSize;

            if (message.ResetTitles)
            {
                definition.Title = defaults.Title;
            }
        }

        _repository.UpdateMany(definitions);

        // Reset the active Movie quality-profile limits, not just the
        // definition editor, matching its normal save path.
        _profileService.UpdateAllSizeLimits(
            definitions.Select(definition => new QualityProfileSizeLimit(
                definition.Quality,
                definition.MinSize,
                definition.MaxSize,
                definition.PreferredSize)).ToArray());
    }

    private void InsertMissingDefinitions()
    {
        var existingDefinitions = _repository.All().ToList();
        var insertList = new List<MovieQualityDefinition>();

        foreach (var defaultDefinition in GetDefaultDefinitions())
        {
            var existing = existingDefinitions.SingleOrDefault(
                definition => definition.Quality == defaultDefinition.Quality);

            if (existing == null)
            {
                insertList.Add(defaultDefinition);
            }
            else
            {
                existingDefinitions.Remove(existing);
            }
        }

        if (insertList.Any())
        {
            _logger.Info(
                "Adding {0} independent Movie quality definitions",
                insertList.Count);
            _repository.InsertMany(insertList);
        }

        if (existingDefinitions.Any())
        {
            _repository.DeleteMany(existingDefinitions);
        }
    }

    private static MovieQualityDefinition WithPresentationMetadata(
        MovieQualityDefinition definition)
    {
        var defaults = GetDefaultDefinition(definition.Quality);
        definition.Weight = defaults.Weight;
        definition.GroupName = defaults.GroupName;
        return definition;
    }

    private static MovieQualityDefinition GetDefaultDefinition(Quality quality)
    {
        return GetDefaultDefinitions()
            .Single(definition => definition.Quality == quality);
    }

    private static List<MovieQualityDefinition> GetDefaultDefinitions()
    {
        return MovieQualityCatalog.DefaultQualityDefinitions
            .OrderBy(definition => definition.Weight)
            .Select(definition => new MovieQualityDefinition(definition.Quality)
            {
                Title = definition.Title,
                GroupName = definition.GroupName,
                Weight = definition.Weight,
                MinSize = definition.MinSize,
                MaxSize = definition.MaxSize,
                PreferredSize = definition.PreferredSize
            })
            .ToList();
    }
}
