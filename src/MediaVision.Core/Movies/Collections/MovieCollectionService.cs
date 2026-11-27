using System.Collections.Generic;
using System.Linq;

namespace MediaVision.Core.Movies.Collections;

public interface IMovieCollectionService
{
    MovieCollection Get(int id);
    List<MovieCollection> All();
    MovieCollection FindByTmdbId(int tmdbId);
    MovieCollection Add(MovieCollection collection);
    MovieCollection Update(MovieCollection collection);
    List<MovieCollection> UpdateMany(List<MovieCollection> collections);
    void Delete(int id);
    List<MovieCollection> AllForTag(int tagId);
    List<MovieCollectionMember> Members(int collectionId);
}

public class MovieCollectionService :
    IMovieCollectionService
{
    private readonly IMovieCollectionRepository _repository;
    private readonly IMovieCollectionMemberRepository _memberRepository;
    private readonly IMovieRepository _movieRepository;

    public MovieCollectionService(
        IMovieCollectionRepository repository,
        IMovieCollectionMemberRepository memberRepository,
        IMovieRepository movieRepository)
    {
        _repository = repository;
        _memberRepository = memberRepository;
        _movieRepository = movieRepository;
    }

    public MovieCollection Get(int id)
    {
        return _repository.Get(id);
    }

    public List<MovieCollection> All()
    {
        return _repository.All()
            .OrderBy(collection => collection.SortTitle)
            .ToList();
    }

    public MovieCollection FindByTmdbId(int tmdbId)
    {
        return tmdbId > 0
            ? _repository.FindByTmdbId(tmdbId)
            : null;
    }

    public MovieCollection Add(MovieCollection collection)
    {
        return _repository.Insert(collection);
    }

    public MovieCollection Update(MovieCollection collection)
    {
        return _repository.Update(collection);
    }

    public List<MovieCollection> UpdateMany(
        List<MovieCollection> collections)
    {
        _repository.UpdateMany(collections);
        return collections;
    }

    public void Delete(int id)
    {
        var members = _memberRepository.AllForCollection(id);
        _memberRepository.DeleteMany(members);

        foreach (var movie in _movieRepository.All()
                     .Where(movie => movie.CollectionId == id))
        {
            movie.CollectionId = 0;
            _movieRepository.Update(movie);
        }

        _repository.Delete(id);
    }

    public List<MovieCollection> AllForTag(int tagId)
    {
        return _repository.All()
            .Where(collection => collection.Tags.Contains(tagId))
            .ToList();
    }

    public List<MovieCollectionMember> Members(int collectionId)
    {
        return _memberRepository.AllForCollection(collectionId);
    }
}
