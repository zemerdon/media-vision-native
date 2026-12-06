using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Movies.Events;
using Newtonsoft.Json;
using NLog;

namespace MediaVision.Core.Movies.Credits;

public interface IMovieCreditService
{
    List<MovieCredit> AllForMovie(int movieId);
    MovieCredit Get(int id);
    bool Refresh(Movie movie);
}

public class MovieCreditService :
    IMovieCreditService,
    IHandle<MovieDeletedEvent>
{
    private static readonly HashSet<string> CastCategories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "actor",
            "actress",
            "self",
            "archive_footage",
            "archive_sound"
        };

    private readonly IMovieCreditRepository _repository;
    private readonly IMovieImdbMetadataLookup _lookup;
    private readonly Logger _logger;

    public MovieCreditService(
        IMovieCreditRepository repository,
        IMovieImdbMetadataLookup lookup,
        Logger logger)
    {
        _repository = repository;
        _lookup = lookup;
        _logger = logger;
    }

    public List<MovieCredit> AllForMovie(int movieId)
    {
        return _repository.AllForMovie(movieId);
    }

    public MovieCredit Get(int id)
    {
        return _repository.Get(id);
    }

    public bool Refresh(Movie movie)
    {
        var imdbId = Parser.Parser.NormalizeImdbId(movie?.ImdbId);
        if (movie == null || movie.Id <= 0 || imdbId == null)
        {
            return false;
        }

        try
        {
            var principals = _lookup.GetPrincipals(imdbId);
            var crew = _lookup.GetCrew(imdbId);

            if (principals == null || crew == null)
            {
                _logger.Debug(
                    "IMDb credits are unavailable for Movie {0}; preserving existing credits",
                    movie);
                return false;
            }

            var credits = BuildCredits(movie.Id, principals, crew);
            Synchronize(movie.Id, credits);

            _logger.Debug(
                "Refreshed {0} Movie credits for {1}",
                credits.Count,
                movie);

            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn(
                ex,
                "Optional IMDb credit refresh failed for Movie {0}; preserving existing credits",
                movie);
            return false;
        }
    }

    public void Handle(MovieDeletedEvent message)
    {
        _repository.DeleteForMovies(
            new List<int> { message.Movie.Id });
    }

    private List<MovieCredit> BuildCredits(
        int movieId,
        List<ImdbPrincipalEntry> principals,
        ImdbCrewEntry crew)
    {
        var credits = new List<MovieCredit>();
        var principalNames = principals
            .Where(principal => !string.IsNullOrWhiteSpace(principal.NameId))
            .GroupBy(
                principal => principal.NameId.Trim(),
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(principal => principal.PrimaryName)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
                StringComparer.OrdinalIgnoreCase);

        foreach (var principal in principals
                     .Where(principal =>
                         !string.IsNullOrWhiteSpace(principal.NameId))
                     .OrderBy(principal => principal.Ordering))
        {
            var category =
                principal.Category?.Trim().ToLowerInvariant();
            var isCast =
                category != null &&
                CastCategories.Contains(category);

            credits.Add(new MovieCredit
            {
                MovieId = movieId,
                PersonImdbId = principal.NameId.Trim().ToLowerInvariant(),
                PersonName = string.IsNullOrWhiteSpace(principal.PrimaryName)
                    ? principal.NameId.Trim().ToLowerInvariant()
                    : principal.PrimaryName.Trim(),
                Category = category,
                Department = isCast
                    ? "Cast"
                    : FormatCategory(category),
                Job = isCast
                    ? null
                    : string.IsNullOrWhiteSpace(principal.Job)
                        ? FormatCategory(category)
                        : principal.Job.Trim(),
                Character = ParseCharacters(principal.Characters),
                Order = principal.Ordering,
                Type = isCast
                    ? MovieCreditType.Cast
                    : MovieCreditType.Crew
            });
        }

        var nextOrder = credits.Count == 0
            ? 0
            : credits.Max(credit => credit.Order) + 1;

        AddSupplementalCrew(
            movieId,
            crew.DirectorIds,
            "director",
            "Directing",
            "Director",
            principalNames,
            credits,
            ref nextOrder);

        AddSupplementalCrew(
            movieId,
            crew.WriterIds,
            "writer",
            "Writing",
            "Writer",
            principalNames,
            credits,
            ref nextOrder);

        return credits
            .GroupBy(
                CreditIdentity,
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(credit => credit.Type)
            .ThenBy(credit => credit.Order)
            .ThenBy(credit => credit.PersonName)
            .ToList();
    }

    private void AddSupplementalCrew(
        int movieId,
        IEnumerable<string> personIds,
        string category,
        string department,
        string job,
        IReadOnlyDictionary<string, string> principalNames,
        ICollection<MovieCredit> credits,
        ref int nextOrder)
    {
        foreach (var rawId in personIds ?? Enumerable.Empty<string>())
        {
            var personId = rawId?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(personId))
            {
                continue;
            }

            if (credits.Any(credit =>
                    credit.Type == MovieCreditType.Crew &&
                    string.Equals(
                        credit.PersonImdbId,
                        personId,
                        StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(
                        credit.Category,
                        category,
                        StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            principalNames.TryGetValue(personId, out var personName);

            if (string.IsNullOrWhiteSpace(personName))
            {
                personName = _lookup.GetName(personId)?.PrimaryName;
            }

            credits.Add(new MovieCredit
            {
                MovieId = movieId,
                PersonImdbId = personId,
                PersonName = string.IsNullOrWhiteSpace(personName)
                    ? personId
                    : personName.Trim(),
                Category = category,
                Department = department,
                Job = job,
                Order = nextOrder++,
                Type = MovieCreditType.Crew
            });
        }
    }

    private void Synchronize(
        int movieId,
        List<MovieCredit> credits)
    {
        var existing = _repository.AllForMovie(movieId);

        foreach (var credit in credits)
        {
            var match = existing.FirstOrDefault(
                current => string.Equals(
                    CreditIdentity(current),
                    CreditIdentity(credit),
                    StringComparison.OrdinalIgnoreCase));

            if (match == null)
            {
                _repository.Insert(credit);
                continue;
            }

            existing.Remove(match);
            credit.Id = match.Id;
            _repository.Update(credit);
        }

        if (existing.Count > 0)
        {
            _repository.DeleteMany(existing);
        }
    }

    private static string CreditIdentity(MovieCredit credit)
    {
        return string.Join(
            "|",
            credit.PersonImdbId ?? string.Empty,
            credit.Type,
            credit.Category ?? string.Empty,
            credit.Job ?? string.Empty,
            credit.Character ?? string.Empty);
    }

    private static string ParseCharacters(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            var characters =
                JsonConvert.DeserializeObject<List<string>>(value);

            if (characters == null || characters.Count == 0)
            {
                return null;
            }

            return string.Join(
                ", ",
                characters.Where(character =>
                    !string.IsNullOrWhiteSpace(character)));
        }
        catch
        {
            return value.Trim();
        }
    }

    private static string FormatCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        return string.Join(
            " ",
            category
                .Split(
                    new[] { '_', '-' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(part =>
                    char.ToUpperInvariant(part[0]) +
                    part.Substring(1)));
    }
}
