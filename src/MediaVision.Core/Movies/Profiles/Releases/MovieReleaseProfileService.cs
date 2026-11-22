using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Movies.Profiles.Releases;

public interface IMovieReleaseProfileService
{
    List<MovieReleaseProfile> All();
    List<MovieReleaseProfile> AllForTag(int tagId);
    List<MovieReleaseProfile> AllForTags(HashSet<int> tagIds);
    List<MovieReleaseProfile> EnabledForTags(HashSet<int> tagIds, int indexerId);
    MovieReleaseProfile Get(int id);
    void Delete(int id);
    MovieReleaseProfile Add(MovieReleaseProfile profile);
    MovieReleaseProfile Update(MovieReleaseProfile profile);
}

public class MovieReleaseProfileService : IMovieReleaseProfileService
{
    private readonly IMovieReleaseProfileRepository _repository;

    public MovieReleaseProfileService(IMovieReleaseProfileRepository repository)
    {
        _repository = repository;
    }

    public List<MovieReleaseProfile> All()
    {
        return _repository.All().ToList();
    }

    public List<MovieReleaseProfile> AllForTag(int tagId)
    {
        return _repository.All()
            .Where(profile => profile.Tags.Contains(tagId))
            .ToList();
    }

    public List<MovieReleaseProfile> AllForTags(HashSet<int> tagIds)
    {
        return _repository.All()
            .Where(profile =>
                profile.Tags.Empty() ||
                profile.Tags.Intersect(tagIds ?? new HashSet<int>()).Any())
            .ToList();
    }

    public List<MovieReleaseProfile> EnabledForTags(
        HashSet<int> tagIds,
        int indexerId)
    {
        return AllForTags(tagIds)
            .Where(profile => profile.Enabled)
            .Where(profile =>
                profile.IndexerId == 0 ||
                profile.IndexerId == indexerId)
            .ToList();
    }

    public MovieReleaseProfile Get(int id)
    {
        return _repository.Get(id);
    }

    public void Delete(int id)
    {
        _repository.Delete(id);
    }

    public MovieReleaseProfile Add(MovieReleaseProfile profile)
    {
        return _repository.Insert(profile);
    }

    public MovieReleaseProfile Update(MovieReleaseProfile profile)
    {
        return _repository.Update(profile);
    }
}
