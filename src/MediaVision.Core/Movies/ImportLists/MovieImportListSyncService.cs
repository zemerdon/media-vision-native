using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.IndexerSearch;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListSyncService :
        IExecute<MovieImportListSyncCommand>
    {
        private readonly IMovieImportListFactory _importListFactory;
        private readonly IMovieImportListStatusService _statusService;
        private readonly IMovieImportListItemService _itemService;
        private readonly IMovieImportListConfigService _configService;
        private readonly IMovieImportListExclusionService _exclusionService;
        private readonly IMovieService _movieService;
        private readonly IMovieDeletionService _movieDeletionService;
        private readonly IAddMovieService _addMovieService;
        private readonly IMovieMetadataSearchService _metadataSearchService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IManageCommandQueue _commandQueue;
        private readonly Logger _logger;

        public MovieImportListSyncService(
            IMovieImportListFactory importListFactory,
            IMovieImportListStatusService statusService,
            IMovieImportListItemService itemService,
            IMovieImportListConfigService configService,
            IMovieImportListExclusionService exclusionService,
            IMovieService movieService,
            IMovieDeletionService movieDeletionService,
            IAddMovieService addMovieService,
            IMovieMetadataSearchService metadataSearchService,
            IMovieRootFolderService rootFolderService,
            IMovieQualityProfileService qualityProfileService,
            IManageCommandQueue commandQueue,
            Logger logger)
        {
            _importListFactory = importListFactory;
            _statusService = statusService;
            _itemService = itemService;
            _configService = configService;
            _exclusionService = exclusionService;
            _movieService = movieService;
            _movieDeletionService = movieDeletionService;
            _addMovieService = addMovieService;
            _metadataSearchService = metadataSearchService;
            _rootFolderService = rootFolderService;
            _qualityProfileService = qualityProfileService;
            _commandQueue = commandQueue;
            _logger = logger;
        }

        public void Execute(MovieImportListSyncCommand message)
        {
            if (message.DefinitionId.HasValue)
            {
                SyncSingleList(message.DefinitionId.Value);
                return;
            }

            SyncAllLists();
        }

        private void SyncSingleList(int definitionId)
        {
            var definition = _importListFactory.Find(definitionId);

            if (definition == null || !definition.Enabled)
            {
                _logger.Debug(
                    "Movie import list {0} is disabled or no longer exists",
                    definitionId);
                return;
            }

            var provider = _importListFactory.GetInstance(definition);

            if (!TryFetchProvider(
                    provider,
                    true,
                    out var fetch,
                    out var attempted) ||
                !attempted)
            {
                return;
            }

            ApplyProviderResult(fetch);
        }

        private void SyncAllLists()
        {
            var fetched = new List<ProviderFetch>();

            foreach (var provider in _importListFactory.Enabled())
            {
                if (!TryFetchProvider(
                        provider,
                        false,
                        out var fetch,
                        out var attempted))
                {
                    _logger.Warn(
                        "Movie Import List full sync aborted before applying any list changes because at least one provider failed.");
                    return;
                }

                if (attempted)
                {
                    fetched.Add(fetch);
                }
            }

            if (fetched.Empty())
            {
                return;
            }

            var removedItems = new List<MovieImportListItem>();

            foreach (var fetch in fetched)
            {
                var removed = ApplyProviderResult(fetch);

                if (fetch.Definition.EnableAutomaticAdd)
                {
                    removedItems.AddRange(removed);
                }
            }

            CleanRemovedMovies(removedItems);
        }

        private bool TryFetchProvider(
            IMovieImportList provider,
            bool force,
            out ProviderFetch fetch,
            out bool attempted)
        {
            fetch = null;
            attempted = false;

            var definition =
                (MovieImportListDefinition)provider.Definition;

            if (!force && !IsDue(provider, definition))
            {
                return true;
            }

            attempted = true;

            _logger.ProgressInfo(
                "Starting Movie Import List Sync for {0}",
                definition.Name);

            var result = provider.Fetch();

            if (result.AnyFailure)
            {
                _logger.Warn(
                    "Movie Import List {0} failed; preserving prior list membership and local Movies",
                    definition.Name);
                return false;
            }

            fetch = new ProviderFetch(
                provider,
                definition,
                result);

            return true;
        }

        private List<MovieImportListItem> ApplyProviderResult(
            ProviderFetch fetch)
        {
            var definition = fetch.Definition;
            var result = fetch.Result;

            var removedItems = _itemService.SyncMoviesForList(
                result.Movies,
                definition.Id);

            _statusService.UpdateListSyncStatus(
                definition.Id,
                removedItems.Any());

            if (definition.EnableAutomaticAdd)
            {
                ProcessListItems(definition, result.Movies);
            }

            _logger.ProgressInfo(
                "Movie Import List Sync completed for {0}. Items found: {1}",
                definition.Name,
                result.Movies.Count);

            return removedItems;
        }

        private bool IsDue(
            IMovieImportList provider,
            MovieImportListDefinition definition)
        {
            if (!definition.Enabled)
            {
                return false;
            }

            var status = _statusService.GetListStatus(definition.Id);

            return status == null ||
                   !status.LastInfoSync.HasValue ||
                   status.LastInfoSync.Value
                       .Add(provider.MinRefreshInterval) <= DateTime.UtcNow;
        }

        private void ProcessListItems(
            MovieImportListDefinition definition,
            List<MovieImportListItem> items)
        {
            if (!_qualityProfileService.Exists(
                    definition.QualityProfileId))
            {
                _logger.Warn(
                    "Movie import list {0} references missing Movie quality profile {1}; skipping automatic add.",
                    definition.Name,
                    definition.QualityProfileId);
                return;
            }

            if (!_rootFolderService.Exists(definition.RootFolderId))
            {
                _logger.Warn(
                    "Movie import list {0} references missing Movie root folder {1}; skipping automatic add.",
                    definition.Name,
                    definition.RootFolderId);
                return;
            }

            var rootFolder =
                _rootFolderService.Get(definition.RootFolderId);

            foreach (var item in items)
            {
                // A list-provided canonical TMDb ID is sufficient and
                // MUST NOT initiate a title-to-IMDb rematch.
                var tmdbOwned = item.TmdbId > 0;
                var imdbId = tmdbOwned
                    ? NormalizeImdbId(item.ImdbId)
                    : ResolveImdbId(item);
                if (!tmdbOwned && imdbId.IsNullOrWhiteSpace())
                {
                    _logger.Debug(
                        "Movie import-list item '{0}' ({1}) has neither a TMDb nor a verified IMDb ID; skipping.",
                        item.Title,
                        item.Year);
                    continue;
                }

                var excluded = (imdbId.IsNotNullOrWhiteSpace() &&
                    _exclusionService.IsExcluded(imdbId)) ||
                    (tmdbOwned && (_exclusionService.All()?.Any(exclusion =>
                        exclusion.TmdbId == item.TmdbId) ?? false));
                if (excluded)
                {
                    _logger.Debug(
                        "Movie import-list item '{0}' ({1}) is excluded by its recorded source identity.",
                        item.Title,
                        item.Year);
                    continue;
                }

                var existing = tmdbOwned
                    ? _movieService.FindByTmdbId(item.TmdbId)
                    : _movieService.FindByImdbId(imdbId);
                existing ??= imdbId.IsNotNullOrWhiteSpace()
                    ? _movieService.FindByImdbId(imdbId)
                    : null;
                if (existing != null)
                {
                    if (tmdbOwned && existing.TmdbId != item.TmdbId)
                    {
                        _logger.Warn(
                            "Movie import-list item {0} conflicts with an existing imported TMDb ID; keeping the original Movie unchanged.",
                            item.Title);
                    }

                    continue;
                }

                try
                {
                    var added = _addMovieService.AddMovie(new Movie
                    {
                        ImdbId = imdbId,
                        TmdbId = item.TmdbId,
                        MetadataSource = tmdbOwned
                            ? MovieMetadataSource.Tmdb
                            : MovieMetadataSource.Imdb,
                        Title = item.Title,
                        Year = item.Year,
                        Monitored = definition.Monitored,
                        MinimumAvailability = definition.MinimumAvailability,
                        RootFolderId = definition.RootFolderId,
                        RootFolderPath = rootFolder.Path,
                        QualityProfileId = definition.QualityProfileId,
                        Tags = new HashSet<int>(definition.Tags)
                    });

                    if (definition.SearchOnAdd)
                    {
                        _commandQueue.Push(
                            new MovieSearchCommand(added.Id));
                    }
                }
                catch (ValidationException ex)
                {
                    _logger.Warn(
                        ex,
                        "Movie import-list item '{0}' could not be added.",
                        item.Title);
                }
                catch (Exception ex)
                {
                    _logger.Error(
                        ex,
                        "Unexpected failure adding Movie import-list item '{0}'.",
                        item.Title);
                }
            }
        }

        private void CleanRemovedMovies(
            List<MovieImportListItem> removedItems)
        {
            if (removedItems.Empty())
            {
                return;
            }

            var config =
                _configService.GetConfig() ??
                MovieImportListConfig.Default;

            if (config.CleanLibraryLevel ==
                    MovieImportListCleanLibraryLevel.Disabled)
            {
                return;
            }

            var currentItems = _itemService.All();

            foreach (var removed in removedItems
                         .GroupBy(GetIdentityKey)
                         .Select(group => group.First()))
            {
                if (currentItems.Any(
                        current => SameIdentity(current, removed)))
                {
                    continue;
                }

                // Preserve the old deletion scope while primary Movie
                // ownership moves to TMDb. Do not expand automatic
                // destructive cleanup to TMDb-only or title-only items.
                // Existing IMDb-linked cleanup requires the optional
                // source TMDb ID to agree as well, if supplied.
                var imdbId = NormalizeImdbId(removed.ImdbId);
                if (imdbId.IsNullOrWhiteSpace())
                {
                    _logger.Debug(
                        "Removed Movie list item '{0}' lacks verified historical cleanup identity; skip destructive reconciliation.",
                        removed.Title);
                    continue;
                }

                var movie = _movieService.FindByImdbId(imdbId);
                if (movie == null ||
                    (removed.TmdbId > 0 && movie.TmdbId != removed.TmdbId))
                {
                    continue;
                }

                switch (config.CleanLibraryLevel)
                {
                    case MovieImportListCleanLibraryLevel.LogOnly:
                        _logger.Info(
                            "Movie {0} was removed from all Movie import lists; cleanup policy is Log Only.",
                            movie);
                        break;

                    case MovieImportListCleanLibraryLevel.KeepAndUnmonitor:
                        if (movie.Monitored)
                        {
                            movie.Monitored = false;
                            _movieService.UpdateMovie(movie);
                        }

                        break;

                    case MovieImportListCleanLibraryLevel.RemoveAndKeep:
                        _movieDeletionService.DeleteMovie(
                            movie.Id,
                            false);
                        break;

                    case MovieImportListCleanLibraryLevel.RemoveAndDelete:
                        _movieDeletionService.DeleteMovie(
                            movie.Id,
                            true);
                        break;
                }
            }
        }

        private string ResolveImdbId(MovieImportListItem item)
        {
            var imdbId = NormalizeImdbId(item.ImdbId);
            if (imdbId.IsNotNullOrWhiteSpace())
            {
                item.ImdbId = imdbId;
                return imdbId;
            }

            if (item.Title.IsNullOrWhiteSpace())
            {
                return null;
            }

            var candidates = _metadataSearchService.Search(
                                 item.Title,
                                 item.Year > 0 ? item.Year : null,
                                 10) ??
                             new List<Movie>();

            var cleanTitle = item.Title.CleanMovieTitle();
            var exact = candidates
                .Where(candidate =>
                    candidate.Title.IsNotNullOrWhiteSpace() &&
                    candidate.Title.CleanMovieTitle() == cleanTitle &&
                    (item.Year <= 0 ||
                     candidate.Year <= 0 ||
                     candidate.Year == item.Year))
                .ToList();

            if (exact.Count != 1)
            {
                return null;
            }

            item.ImdbId =
                NormalizeImdbId(exact[0].ImdbId);

            return item.ImdbId;
        }

        private static bool SameIdentity(
            MovieImportListItem first,
            MovieImportListItem second)
        {
            if (first.TmdbId > 0 && second.TmdbId > 0)
            {
                return first.TmdbId == second.TmdbId;
            }

            var firstImdb = NormalizeImdbId(first.ImdbId);
            var secondImdb = NormalizeImdbId(second.ImdbId);

            if (firstImdb.IsNotNullOrWhiteSpace() &&
                secondImdb.IsNotNullOrWhiteSpace() &&
                firstImdb == secondImdb)
            {
                return true;
            }

            if (first.TmdbId > 0 &&
                second.TmdbId > 0 &&
                first.TmdbId == second.TmdbId)
            {
                return true;
            }

            return first.Title.IsNotNullOrWhiteSpace() &&
                   second.Title.IsNotNullOrWhiteSpace() &&
                   first.Year == second.Year &&
                   first.Title.EqualsIgnoreCase(second.Title);
        }

        private static string GetIdentityKey(
            MovieImportListItem item)
        {
            if (item.TmdbId > 0)
            {
                return "tmdb:" + item.TmdbId;
            }

            var imdbId = NormalizeImdbId(item.ImdbId);
            if (imdbId.IsNotNullOrWhiteSpace())
            {
                return "imdb:" + imdbId;
            }

            return "title:" +
                   (item.Title ?? string.Empty).CleanMovieTitle() +
                   ":" +
                   item.Year;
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

        private sealed class ProviderFetch
        {
            public ProviderFetch(
                IMovieImportList provider,
                MovieImportListDefinition definition,
                MovieImportListFetchResult result)
            {
                Provider = provider;
                Definition = definition;
                Result = result;
            }

            public IMovieImportList Provider { get; }
            public MovieImportListDefinition Definition { get; }
            public MovieImportListFetchResult Result { get; }
        }
    }
}
