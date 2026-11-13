using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Common.Extensions;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.RootFolders;

namespace MediaVision.Core.Movies.AutoTagging;

public interface IMovieAutoTaggingService
{
    void Update(MovieAutoTag autoTag);
    MovieAutoTag Insert(MovieAutoTag autoTag);
    List<MovieAutoTag> All();
    MovieAutoTag GetById(int id);
    void Delete(int id);
    List<MovieAutoTag> AllForTag(int tagId);
    MovieAutoTaggingChanges GetTagChanges(Movie movie);
}

public class MovieAutoTaggingService : IMovieAutoTaggingService
{
    private readonly IMovieAutoTaggingRepository _repository;
    private readonly IMovieRootFolderService _rootFolderService;
    private readonly IEventAggregator _eventAggregator;
    private readonly ICached<Dictionary<int, MovieAutoTag>> _cache;

    public MovieAutoTaggingService(
        IMovieAutoTaggingRepository repository,
        IMovieRootFolderService rootFolderService,
        IEventAggregator eventAggregator,
        ICacheManager cacheManager)
    {
        _repository = repository;
        _rootFolderService = rootFolderService;
        _eventAggregator = eventAggregator;
        _cache = cacheManager.GetCache<Dictionary<int, MovieAutoTag>>(
            typeof(MovieAutoTag),
            "movieAutoTags");
    }

    private Dictionary<int, MovieAutoTag> AllDictionary()
    {
        return _cache.Get(
            "all",
            () => _repository.All().ToDictionary(autoTag => autoTag.Id));
    }

    public List<MovieAutoTag> All()
    {
        return AllDictionary().Values.ToList();
    }

    public MovieAutoTag GetById(int id)
    {
        return AllDictionary()[id];
    }

    public void Update(MovieAutoTag autoTag)
    {
        _repository.Update(autoTag);
        _cache.Clear();
        _eventAggregator.PublishEvent(new MovieAutoTagsUpdatedEvent());
    }

    public MovieAutoTag Insert(MovieAutoTag autoTag)
    {
        var result = _repository.Insert(autoTag);
        _cache.Clear();
        _eventAggregator.PublishEvent(new MovieAutoTagsUpdatedEvent());
        return result;
    }

    public void Delete(int id)
    {
        _repository.Delete(id);
        _cache.Clear();
        _eventAggregator.PublishEvent(new MovieAutoTagsUpdatedEvent());
    }

    public List<MovieAutoTag> AllForTag(int tagId)
    {
        return All().Where(autoTag => autoTag.Tags.Contains(tagId)).ToList();
    }

    public MovieAutoTaggingChanges GetTagChanges(Movie movie)
    {
        var autoTags = All();
        var changes = new MovieAutoTaggingChanges();

        if (autoTags.Empty())
        {
            return changes;
        }

        movie.RootFolderPath =
            _rootFolderService.GetBestRootFolderPath(movie.Path);

        foreach (var autoTag in autoTags)
        {
            var specificationMatches = autoTag.Specifications
                .GroupBy(specification => specification.GetType())
                .Select(group => new MovieSpecificationMatchesGroup
                {
                    Matches = group.ToDictionary(
                        specification => specification,
                        specification => specification.IsSatisfiedBy(movie))
                })
                .ToList();

            var allMatch = specificationMatches.All(group => group.DidMatch);

            if (allMatch)
            {
                foreach (var tag in autoTag.Tags)
                {
                    if (!movie.Tags.Contains(tag))
                    {
                        changes.TagsToAdd.Add(tag);
                    }
                }

                continue;
            }

            if (autoTag.RemoveTagsAutomatically)
            {
                foreach (var tag in autoTag.Tags)
                {
                    changes.TagsToRemove.Add(tag);
                }
            }
        }

        return changes;
    }
}
