using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Movies.Profiles.Delay;

public interface IMovieDelayProfileService
{
    MovieDelayProfile Add(MovieDelayProfile profile);
    MovieDelayProfile Update(MovieDelayProfile profile);
    void Delete(int id);
    List<MovieDelayProfile> All();
    MovieDelayProfile Get(int id);
    List<MovieDelayProfile> AllForTag(int tagId);
    List<MovieDelayProfile> AllForTags(HashSet<int> tagIds);
    MovieDelayProfile BestForTags(HashSet<int> tagIds);
    List<MovieDelayProfile> Reorder(int id, int? afterId);
}

public class MovieDelayProfileService : IMovieDelayProfileService
{
    private readonly IMovieDelayProfileRepository _repository;
    private readonly ICached<MovieDelayProfile> _bestForTagsCache;

    public MovieDelayProfileService(
        IMovieDelayProfileRepository repository,
        ICacheManager cacheManager)
    {
        _repository = repository;
        _bestForTagsCache =
            cacheManager.GetCache<MovieDelayProfile>(GetType(), "best");
    }

    public MovieDelayProfile Add(MovieDelayProfile profile)
    {
        profile.Order = _repository.Count();

        var result = _repository.Insert(profile);
        _bestForTagsCache.Clear();

        return result;
    }

    public MovieDelayProfile Update(MovieDelayProfile profile)
    {
        var result = _repository.Update(profile);
        _bestForTagsCache.Clear();
        return result;
    }

    public void Delete(int id)
    {
        _repository.Delete(id);

        var all = All().OrderBy(profile => profile.Order).ToList();

        for (var index = 0; index < all.Count; index++)
        {
            if (all[index].Id == 1)
            {
                continue;
            }

            all[index].Order = index + 1;
        }

        _repository.UpdateMany(all);
        _bestForTagsCache.Clear();
    }

    public List<MovieDelayProfile> All()
    {
        return _repository.All().ToList();
    }

    public MovieDelayProfile Get(int id)
    {
        return _repository.Get(id);
    }

    public List<MovieDelayProfile> AllForTag(int tagId)
    {
        return All()
            .Where(profile => profile.Tags.Contains(tagId))
            .ToList();
    }

    public List<MovieDelayProfile> AllForTags(HashSet<int> tagIds)
    {
        tagIds ??= new HashSet<int>();

        return All()
            .Where(profile =>
                profile.Tags.Intersect(tagIds).Any() ||
                profile.Tags.Empty())
            .ToList();
    }

    public MovieDelayProfile BestForTags(HashSet<int> tagIds)
    {
        tagIds ??= new HashSet<int>();

        var key = "-" +
                  tagIds
                      .OrderBy(value => value)
                      .Select(value => value.ToString())
                      .Join(",");

        return _bestForTagsCache.Get(
            key,
            () => FetchBestForTags(tagIds),
            TimeSpan.FromSeconds(30));
    }

    public List<MovieDelayProfile> Reorder(int id, int? afterId)
    {
        var all = All().OrderBy(profile => profile.Order).ToList();

        var moving = all.SingleOrDefault(profile => profile.Id == id);
        var after = afterId.HasValue
            ? all.SingleOrDefault(profile => profile.Id == afterId)
            : null;

        if (moving == null)
        {
            return all;
        }

        var afterOrder = GetAfterOrder(moving, after);
        var afterCount = afterOrder + 2;
        var movingOrder = moving.Order;

        foreach (var profile in all)
        {
            if (profile.Id == 1)
            {
                continue;
            }

            if (profile.Id == id)
            {
                profile.Order = afterOrder + 1;
            }
            else if (profile.Id == after?.Id)
            {
                profile.Order = afterOrder;
            }
            else if (profile.Order > afterOrder)
            {
                profile.Order = afterCount;
                afterCount++;
            }
            else if (profile.Order > movingOrder)
            {
                profile.Order--;
            }
        }

        _repository.UpdateMany(all);
        _bestForTagsCache.Clear();

        return All();
    }

    private MovieDelayProfile FetchBestForTags(HashSet<int> tagIds)
    {
        return _repository.All()
                   .Where(profile =>
                       profile.Tags.Intersect(tagIds).Any() ||
                       profile.Tags.Empty())
                   .OrderBy(profile => profile.Order)
                   .FirstOrDefault() ??
               MovieDelayProfile.Default;
    }

    private static int GetAfterOrder(
        MovieDelayProfile moving,
        MovieDelayProfile after)
    {
        if (after == null)
        {
            return 0;
        }

        return moving.Order < after.Order
            ? after.Order - 1
            : after.Order;
    }
}
