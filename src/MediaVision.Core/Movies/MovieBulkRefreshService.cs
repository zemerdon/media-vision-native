using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.Commands;
using NLog;

namespace MediaVision.Core.Movies
{
    /// <summary>
    /// Movie metadata refresh is slow I/O. It must run in the tracked command
    /// queue, not a synchronous request that times out on large libraries.
    /// Series has its own completely independent refresh implementation.
    /// </summary>
    public class MovieBulkRefreshService : IExecute<RefreshMoviesCommand>
    {
        private readonly IMovieService _movies;
        private readonly IMovieRefreshService _refresher;
        private readonly ICommandResultReporter _resultReporter;
        private readonly Logger _logger;

        public MovieBulkRefreshService(
            IMovieService movies,
            IMovieRefreshService refresher,
            ICommandResultReporter resultReporter,
            Logger logger)
        {
            _movies = movies;
            _refresher = refresher;
            _resultReporter = resultReporter;
            _logger = logger;
        }

        public void Execute(RefreshMoviesCommand command)
        {
            if (!command.All && (command.MovieIds == null || command.MovieIds.Count == 0))
            {
                throw new InvalidOperationException(
                    "Movie refresh has no selected titles. Explicit All=true is required to refresh the whole Movies library.");
            }

            var available = _movies.GetAllMovies()
                .Where(movie => movie != null && movie.Id > 0)
                .ToList();
            var selected = command.All
                ? available
                : available.Where(movie => command.MovieIds.Contains(movie.Id)).ToList();
            var targets = selected
                .GroupBy(movie => movie.Id)
                .Select(group => group.First())
                .OrderBy(movie => movie.Id)
                .ToList();

            if (!command.All && targets.Count != command.MovieIds.Distinct().Count())
            {
                throw new InvalidOperationException(
                    "Movie refresh selection contains unknown Movie IDs; no refresh was started.");
            }

            var total = targets.Count;
            var completed = 0;
            var unchanged = 0;
            var failures = new List<string>();
            _logger.ProgressInfo(
                "MOVIE_REFRESH_PROGRESS 0/{0} refreshed=0 unchanged=0 failed=0", total);

            foreach (var movie in targets)
            {
                try
                {
                    var refreshed = _refresher.RefreshMovie(movie.Id);

                    // Some legacy/unsupported metadata identities preserve
                    // their existing record by design. Report that outcome.
                    if (refreshed == null || !refreshed.LastInfoSync.HasValue ||
                        (movie.LastInfoSync.HasValue &&
                         refreshed.LastInfoSync.Value <= movie.LastInfoSync.Value))
                    {
                        unchanged++;
                        _logger.Debug(
                            "Movie metadata unchanged/skipped for {0} ({1}); check provider identity and configuration.",
                            movie.Title,
                            movie.Id);
                    }
                }
                catch (Exception exception)
                {
                    _logger.Error(
                        exception,
                        "Movie Update All failed to refresh '{0}' (ID {1}); existing library data retained.",
                        movie.Title,
                        movie.Id);
                    failures.Add($"{movie.Title} ({movie.Id})");
                }

                completed++;
                if (completed == total || completed % 10 == 0)
                {
                    _logger.ProgressInfo(
                        "MOVIE_REFRESH_PROGRESS {0}/{1} refreshed={2} unchanged={3} failed={4} title={5}",
                        completed,
                        total,
                        completed - unchanged - failures.Count,
                        unchanged,
                        failures.Count,
                        movie.Title);
                }
            }

            if (failures.Count > 0)
            {
                var examples = string.Join("; ", failures.Take(5));
                throw new InvalidOperationException(
                    $"Movie refresh finished {completed}/{total}: {failures.Count} failed, {unchanged} unchanged/skipped. " +
                    $"Examples: {examples}. Check Movie logs for individual causes.");
            }

            if (unchanged > 0)
            {
                _resultReporter.Report(CommandResult.Indeterminate);
                _logger.Warn(
                    "Movie refresh finished {0}/{1}; {2} entries unchanged/skipped by metadata provider. Check Movies logs.",
                    completed,
                    total,
                    unchanged);
            }

            _logger.ProgressInfo(
                "Movies metadata refresh complete: {0} updated, {1} unchanged/skipped, {2} failed.",
                completed - unchanged,
                unchanged,
                failures.Count);
        }
    }
}
