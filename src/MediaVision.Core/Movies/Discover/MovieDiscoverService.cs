using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.IndexerSearch;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Parser;

namespace MediaVision.Core.Movies.Discover;

public interface IMovieDiscoverService
{
    List<MovieDiscoverItem> All();
    Movie Add(MovieDiscoverAddOptions options);
    MovieImportListExclusion Exclude(MovieDiscoverIdentity identity);
    void Refresh();
}

public class MovieDiscoverService : IMovieDiscoverService
{
    private readonly IMovieImportListFactory _importListFactory;
    private readonly IMovieImportListItemService _itemService;
    private readonly IMovieImportListExclusionService _exclusionService;
    private readonly IMovieService _movieService;
    private readonly IMovieMetadataSearchService _metadataSearchService;
    private readonly IAddMovieService _addMovieService;
    private readonly IMovieRootFolderService _rootFolderService;
    private readonly IMovieQualityProfileService _qualityProfileService;
    private readonly IManageCommandQueue _commandQueue;

    public MovieDiscoverService(
        IMovieImportListFactory importListFactory,
        IMovieImportListItemService itemService,
        IMovieImportListExclusionService exclusionService,
        IMovieService movieService,
        IMovieMetadataSearchService metadataSearchService,
        IAddMovieService addMovieService,
        IMovieRootFolderService rootFolderService,
        IMovieQualityProfileService qualityProfileService,
        IManageCommandQueue commandQueue)
    {
        _importListFactory = importListFactory;
        _itemService = itemService;
        _exclusionService = exclusionService;
        _movieService = movieService;
        _metadataSearchService = metadataSearchService;
        _addMovieService = addMovieService;
        _rootFolderService = rootFolderService;
        _qualityProfileService = qualityProfileService;
        _commandQueue = commandQueue;
    }

    public List<MovieDiscoverItem> All()
    {
        var enabledIds = _importListFactory.Enabled(false)
            .Select(provider => provider.Definition.Id)
            .ToHashSet();

        if (enabledIds.Empty())
        {
            return new List<MovieDiscoverItem>();
        }

        var existingMovies = _movieService.GetAllMovies();
        var exclusions = _exclusionService.All();

        var items = _itemService.All()
            .Where(item => enabledIds.Contains(item.MovieImportListId))
            .ToList();

        var tmdbToImdb = items
            .Where(item =>
                item.TmdbId > 0 &&
                Parser.Parser.NormalizeImdbId(item.ImdbId) != null)
            .GroupBy(item => item.TmdbId)
            .Select(group => new
            {
                TmdbId = group.Key,
                ImdbIds = group
                    .Select(item =>
                        Parser.Parser.NormalizeImdbId(item.ImdbId))
                    .Where(imdbId => imdbId != null)
                    .Distinct()
                    .ToList()
            })
            .Where(group => group.ImdbIds.Count == 1)
            .ToDictionary(
                group => group.TmdbId,
                group => group.ImdbIds[0]);

        return items
            .GroupBy(item => GetIdentityKey(item, tmdbToImdb))
            .Select(group => BuildItem(
                group.ToList(),
                existingMovies,
                exclusions))
            .OrderBy(item => item.Title)
            .ThenBy(item => item.Year)
            .ToList();
    }

    public Movie Add(MovieDiscoverAddOptions options)
    {
        if (options == null)
        {
            throw new ValidationException(
                "Movie Discover add request is required");
        }

        var imdbId = ResolveImdbId(
            options.ImdbId,
            options.TmdbId,
            options.Title,
            options.Year);

        var existing = _movieService.FindByImdbId(imdbId);
        if (existing != null)
        {
            return existing;
        }

        if (_exclusionService.IsExcluded(imdbId))
        {
            throw new ValidationException(
                "Movie is excluded from Movie import/discovery");
        }

        if (!_rootFolderService.Exists(options.RootFolderId))
        {
            throw new ValidationException(
                "Movie root folder does not exist");
        }

        if (!_qualityProfileService.Exists(
                options.QualityProfileId))
        {
            throw new ValidationException(
                "Movie quality profile does not exist");
        }

        var rootFolder =
            _rootFolderService.Get(options.RootFolderId);

        var added = _addMovieService.AddMovie(new Movie
        {
            ImdbId = imdbId,
            TmdbId = options.TmdbId,
            MetadataSource = MovieMetadataSource.Imdb,
            Title = options.Title,
            Year = options.Year,
            Monitored = options.Monitored,
            MinimumAvailability = options.MinimumAvailability,
            RootFolderId = options.RootFolderId,
            RootFolderPath = rootFolder.Path,
            QualityProfileId = options.QualityProfileId,
            Tags = new HashSet<int>(
                options.Tags ?? new HashSet<int>())
        });

        if (options.SearchOnAdd)
        {
            _commandQueue.Push(
                new MovieSearchCommand(added.Id));
        }

        return added;
    }

    public MovieImportListExclusion Exclude(
        MovieDiscoverIdentity identity)
    {
        if (identity == null)
        {
            throw new ValidationException(
                "Movie Discover identity is required");
        }

        var imdbId = ResolveImdbId(
            identity.ImdbId,
            identity.TmdbId,
            identity.Title,
            identity.Year);

        var existing = _exclusionService.FindByImdbId(imdbId);
        if (existing != null)
        {
            return existing;
        }

        return _exclusionService.Add(
            new MovieImportListExclusion
            {
                ImdbId = imdbId,
                TmdbId = identity.TmdbId,
                Title = identity.Title,
                Year = identity.Year
            });
    }

    public void Refresh()
    {
        _commandQueue.Push(
            new MovieImportListSyncCommand());
    }

    private string ResolveImdbId(
        string suppliedImdbId,
        int tmdbId,
        string title,
        int year)
    {
        var normalized =
            Parser.Parser.NormalizeImdbId(suppliedImdbId);

        if (normalized.IsNotNullOrWhiteSpace())
        {
            return normalized;
        }

        if (title.IsNullOrWhiteSpace())
        {
            throw new ValidationException(
                "A valid IMDb ID or resolvable Movie title is required");
        }

        var candidates = _metadataSearchService.Search(
                             title,
                             year > 0 ? year : null,
                             10) ??
                         new List<Movie>();

        var imdbCandidates = candidates
            .Where(movie =>
                Parser.Parser.NormalizeImdbId(movie.ImdbId) != null)
            .ToList();

        if (tmdbId > 0)
        {
            var tmdbMatch = imdbCandidates
                .Where(movie => movie.TmdbId == tmdbId)
                .Select(movie =>
                    Parser.Parser.NormalizeImdbId(movie.ImdbId))
                .Distinct()
                .ToList();

            if (tmdbMatch.Count == 1)
            {
                return tmdbMatch[0];
            }
        }

        var cleanTitle = title.CleanMovieTitle();
        var exact = imdbCandidates
            .Where(movie =>
                movie.Title.IsNotNullOrWhiteSpace() &&
                movie.Title.CleanMovieTitle() == cleanTitle &&
                (year <= 0 ||
                 movie.Year <= 0 ||
                 movie.Year == year))
            .Select(movie =>
                Parser.Parser.NormalizeImdbId(movie.ImdbId))
            .Distinct()
            .ToList();

        if (exact.Count == 1)
        {
            return exact[0];
        }

        throw new ValidationException(
            "Movie Discover item could not be resolved to one IMDb Movie");
    }

    private static MovieDiscoverItem BuildItem(
        List<MovieImportListItem> items,
        List<Movie> existingMovies,
        List<MovieImportListExclusion> exclusions)
    {
        var representative = items
            .OrderByDescending(item =>
                Parser.Parser.NormalizeImdbId(item.ImdbId) != null)
            .ThenByDescending(item => item.TmdbId > 0)
            .First();

        var imdbId =
            Parser.Parser.NormalizeImdbId(representative.ImdbId);

        var existing = imdbId != null
            ? existingMovies.FirstOrDefault(movie =>
                Parser.Parser.NormalizeImdbId(movie.ImdbId) ==
                imdbId)
            : null;

        existing ??= representative.TmdbId > 0
            ? existingMovies.FirstOrDefault(movie =>
                movie.TmdbId == representative.TmdbId)
            : null;

        var excluded = imdbId != null &&
                       exclusions.Any(exclusion =>
                           Parser.Parser.NormalizeImdbId(
                               exclusion.ImdbId) == imdbId);

        return new MovieDiscoverItem
        {
            ImdbId = imdbId,
            TmdbId = representative.TmdbId,
            Title = representative.Title,
            Year = representative.Year,
            ReleaseDate = representative.ReleaseDate,
            ListIds = items
                .Select(item => item.MovieImportListId)
                .ToHashSet(),
            ExistingMovieId = existing?.Id,
            IsExisting = existing != null,
            IsExcluded = excluded,
            CanAdd = existing == null &&
                     !excluded &&
                     (imdbId != null ||
                      representative.Title.IsNotNullOrWhiteSpace()),
            NeedsImdbResolution = imdbId == null
        };
    }

    private static string GetIdentityKey(
        MovieImportListItem item,
        Dictionary<int, string> tmdbToImdb)
    {
        var imdbId =
            Parser.Parser.NormalizeImdbId(item.ImdbId);

        if (imdbId != null)
        {
            return $"imdb:{imdbId}";
        }

        if (item.TmdbId > 0 &&
            tmdbToImdb.TryGetValue(item.TmdbId, out var mappedImdbId))
        {
            return $"imdb:{mappedImdbId}";
        }

        if (item.TmdbId > 0)
        {
            return $"tmdb:{item.TmdbId}";
        }

        return $"title:{item.Title?.CleanMovieTitle()}:{item.Year}";
    }
}
