using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Movies.ImportLists;

public interface IMovieImportListExclusionService
{
    MovieImportListExclusion Add(MovieImportListExclusion exclusion);
    MovieImportListExclusion Update(MovieImportListExclusion exclusion);
    void Delete(int id);
    void Delete(List<int> ids);
    MovieImportListExclusion Get(int id);
    MovieImportListExclusion FindByImdbId(string imdbId);
    bool IsExcluded(string imdbId);
    List<MovieImportListExclusion> All();
}

public class MovieImportListExclusionService :
    IMovieImportListExclusionService
{
    private readonly IMovieImportListExclusionRepository _repository;

    public MovieImportListExclusionService(
        IMovieImportListExclusionRepository repository)
    {
        _repository = repository;
    }

    public MovieImportListExclusion Add(MovieImportListExclusion exclusion)
    {
        Normalize(exclusion);
        return _repository.Insert(exclusion);
    }

    public MovieImportListExclusion Update(MovieImportListExclusion exclusion)
    {
        Normalize(exclusion);
        return _repository.Update(exclusion);
    }

    public void Delete(int id)
    {
        _repository.Delete(id);
    }

    public void Delete(List<int> ids)
    {
        _repository.DeleteMany(ids);
    }

    public MovieImportListExclusion Get(int id)
    {
        return _repository.Get(id);
    }

    public MovieImportListExclusion FindByImdbId(string imdbId)
    {
        var normalized = NormalizeImdbId(imdbId);

        return normalized.IsNullOrWhiteSpace()
            ? null
            : _repository.FindByImdbId(normalized);
    }

    public bool IsExcluded(string imdbId)
    {
        return FindByImdbId(imdbId) != null;
    }

    public List<MovieImportListExclusion> All()
    {
        return _repository.All()
            .OrderBy(exclusion => exclusion.Title)
            .ThenBy(exclusion => exclusion.Year)
            .ToList();
    }

    private static void Normalize(MovieImportListExclusion exclusion)
    {
        exclusion.ImdbId = NormalizeImdbId(exclusion.ImdbId);
        exclusion.Title = exclusion.Title?.Trim() ?? string.Empty;
    }

    private static string NormalizeImdbId(string imdbId)
    {
        if (imdbId.IsNullOrWhiteSpace())
        {
            return null;
        }

        return Parser.Parser.NormalizeImdbId(
            imdbId.Trim().ToLowerInvariant());
    }
}
