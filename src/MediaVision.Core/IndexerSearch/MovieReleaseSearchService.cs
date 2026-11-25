using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Indexers;
using MediaVision.Core.IndexerSearch.Definitions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.IndexerSearch
{
    public interface IMovieReleaseSearchService
    {
        Task<List<RemoteMovie>> Search(int movieId, bool interactiveSearch);
        Task<List<RemoteMovie>> Search(Movie movie, bool interactiveSearch);
        Task<List<RemoteMovie>> Search(int movieId, bool userInvokedSearch, bool interactiveSearch);
        Task<List<RemoteMovie>> Search(Movie movie, bool userInvokedSearch, bool interactiveSearch);
        Task<List<RemoteMovie>> Optimize(Movie movie, int minimumSavingsPercent);
    }

    public class MovieReleaseSearchService : IMovieReleaseSearchService
    {
        private readonly IMovieIndexerFactory _movieIndexerFactory;
        private readonly IMovieService _movieService;
        private readonly IMovieParsingService _movieParsingService;
        private readonly IMovieReleaseDecisionService _movieReleaseDecisionService;
        private readonly IMovieFileService _movieFiles;
        private readonly Logger _logger;

        public MovieReleaseSearchService(IMovieIndexerFactory movieIndexerFactory,
                                         IMovieService movieService,
                                         IMovieParsingService movieParsingService,
                                         IMovieReleaseDecisionService movieReleaseDecisionService,
                                         IMovieFileService movieFiles,
                                         Logger logger)
        {
            _movieIndexerFactory = movieIndexerFactory;
            _movieService = movieService;
            _movieParsingService = movieParsingService;
            _movieReleaseDecisionService = movieReleaseDecisionService;
            _movieFiles = movieFiles;
            _logger = logger;
        }

        public Task<List<RemoteMovie>> Search(int movieId, bool interactiveSearch)
        {
            return Search(
                _movieService.GetMovie(movieId),
                interactiveSearch,
                interactiveSearch);
        }

        public Task<List<RemoteMovie>> Search(Movie movie, bool interactiveSearch)
        {
            return Search(movie, interactiveSearch, interactiveSearch);
        }

        public Task<List<RemoteMovie>> Search(
            int movieId,
            bool userInvokedSearch,
            bool interactiveSearch)
        {
            return Search(
                _movieService.GetMovie(movieId),
                userInvokedSearch,
                interactiveSearch);
        }

        public Task<List<RemoteMovie>> Optimize(Movie movie, int minimumSavingsPercent)
        {
            if (!Optimization.SizeOptimizationPolicy.IsValidPercentage(minimumSavingsPercent))
            {
                throw new ArgumentOutOfRangeException(nameof(minimumSavingsPercent));
            }

            return SearchInternal(movie, true, false, minimumSavingsPercent);
        }

        public Task<List<RemoteMovie>> Search(
            Movie movie,
            bool userInvokedSearch,
            bool interactiveSearch)
        {
            return SearchInternal(movie, userInvokedSearch, interactiveSearch, null);
        }

        private async Task<List<RemoteMovie>> SearchInternal(
            Movie movie,
            bool userInvokedSearch,
            bool interactiveSearch,
            int? minimumSavingsPercent)
        {
            var criteria = new MovieSearchCriteria
            {
                Movie = movie,
                InteractiveSearch = interactiveSearch,
                UserInvokedSearch = userInvokedSearch,
                SceneTitles = new[] { movie.Title, movie.OriginalTitle }
                    .Where(title => !string.IsNullOrWhiteSpace(title))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };

            var movieIndexers = interactiveSearch
                ? _movieIndexerFactory.InteractiveSearchEnabled()
                : _movieIndexerFactory.AutomaticSearchEnabled();

            movieIndexers = movieIndexers
                .Where(indexer =>
                    indexer.Definition.Tags.Count == 0 ||
                    indexer.Definition.Tags.Intersect(movie.Tags).Any())
                .ToList();

            _logger.ProgressInfo("Searching Movie indexers for {0}. {1} Movie indexers", movie, movieIndexers.Count);

            var fileIdentity = string.Empty;
            if (minimumSavingsPercent.HasValue)
            {
                var registeredFiles = _movieFiles.GetFilesByMovie(movie.Id) ?? new List<MovieFile>();
                fileIdentity = string.Join(",", registeredFiles.OrderBy(file => file.Id)
                    .Select(file => $"{file.Id}:{file.Size}:{file.RelativePath}:{file.Quality}"));
            }

            var run = minimumSavingsPercent.HasValue
                ? OptimizationRunControl.Read("movie") : null;
            var isDryRun = run?.Running == true && run.PreviewOnly;
            var tasks = movieIndexers.Select(indexer =>
                Fetch(indexer, criteria, minimumSavingsPercent.HasValue, isDryRun, fileIdentity));
            var batches = await Task.WhenAll(tasks);
            var reports = batches.SelectMany(batch => batch);

            var mapped = new List<RemoteMovie>();

            foreach (var report in reports)
            {
                var remoteMovie = _movieParsingService.ParseAndMap(report.Title, report.ImdbId);
                if (remoteMovie?.Movie?.Id != movie.Id)
                {
                    continue;
                }

                remoteMovie.Release = report;
                remoteMovie.MovieRequested = true;
                remoteMovie.UserInvokedSearch = userInvokedSearch;
                remoteMovie.OptimizationMinimumSavingsPercent = minimumSavingsPercent;
                remoteMovie.ReleaseSource = interactiveSearch ? ReleaseSourceType.InteractiveSearch : ReleaseSourceType.Search;
                _movieReleaseDecisionService.Evaluate(remoteMovie);
                mapped.Add(remoteMovie);
            }

            return mapped
                .GroupBy(remoteMovie => remoteMovie.Release.Guid)
                .Select(group => group.First())
                .ToList();
        }

        private async Task<IList<ReleaseInfo>> Fetch(
            IMovieIndexer indexer,
            MovieSearchCriteria criteria,
            bool optimizing,
            bool isDryRun,
            string fileIdentity)
        {
            try
            {
                var key = string.Empty;
                var canCache = false;
                if (optimizing)
                {
                    try
                    {
                        var indexerSettings = indexer.Definition.Settings;
                        var settings = indexerSettings == null
                            ? string.Empty
                            : JsonSerializer.Serialize(indexerSettings, indexerSettings.GetType());
                        key = OptimizationSearchReportCache.Fingerprint(
                            "movie",
                            indexer.Definition.Id.ToString(),
                            indexer.Definition.Name ?? string.Empty,
                            settings,
                            criteria.Movie.Id.ToString(),
                            criteria.Movie.Title ?? string.Empty,
                            criteria.Movie.OriginalTitle ?? string.Empty,
                            criteria.Movie.ImdbId ?? string.Empty,
                            criteria.Movie.Year.ToString(),
                            criteria.Movie.QualityProfileId.ToString(),
                            criteria.Movie.Path ?? string.Empty,
                            fileIdentity,
                            string.Join(",", (criteria.Movie.Tags ?? new HashSet<int>()).OrderBy(tag => tag)),
                            string.Join(",", criteria.QueryTitles));
                        canCache = true;
                    }
                    catch (Exception ex)
                    {
                        _logger.Debug(ex, "Dry Run cache fingerprint unavailable; fetching Movie indexer normally.");
                    }
                }

                if (canCache && !isDryRun &&
                    OptimizationSearchReportCache.TryGet("movie", key, out var cached))
                {
                    OptimizationRunControl.ReportCacheHit("movie");
                    _logger.Debug("Reusing fresh Movies Dry Run indexer response; decisions will be re-evaluated.");
                    return cached;
                }

                var fetched = await indexer.Fetch(criteria);
                if (canCache && isDryRun)
                {
                    OptimizationSearchReportCache.Store("movie", key, fetched);
                }

                return fetched;
            }
            catch (Exception ex)
            {
                if (optimizing)
                {
                    OptimizationRunControl.ReportIndexerFailure("movie", indexer.Definition.Name);
                }

                _logger.Error(ex, "Error while searching Movie indexer {0} for {1}", indexer.Definition.Name, criteria);
                return Array.Empty<ReleaseInfo>();
            }
        }
    }
}
