using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Exceptions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Optimization;
using NLog;

namespace MediaVision.Core.IndexerSearch
{
    public class MovieOptimizationService : IExecute<OptimizeMovieCommand>
    {
        private readonly IMovieService _movies;
        private readonly IMovieReleaseSearchService _search;
        private readonly IMovieReleasePrioritizationService _prioritization;
        private readonly IMovieDownloadService _downloads;
        private readonly MediaVision.Core.MediaFiles.IMovieFileService _movieFiles;
        private readonly Logger _logger;

        public MovieOptimizationService(
            IMovieService movies,
            IMovieReleaseSearchService search,
            IMovieReleasePrioritizationService prioritization,
            IMovieDownloadService downloads,
            MediaVision.Core.MediaFiles.IMovieFileService movieFiles,
            Logger logger)
        {
            _movies = movies;
            _search = search;
            _prioritization = prioritization;
            _downloads = downloads;
            _movieFiles = movieFiles;
            _logger = logger;
        }

        public void Execute(OptimizeMovieCommand message)
        {
            if (!SizeOptimizationPolicy.IsValidPercentage(message.MinimumSavingsPercent))
            {
                throw new ArgumentOutOfRangeException(nameof(message.MinimumSavingsPercent));
            }

            var runId = OptimizationRunControl.Begin("movie", message.PreviewOnly);
            try
            {
            var selected = message.All
                ? _movies.GetAllMovies()
                : _movies.GetAllMovies()
                    .Where(movie => message.MovieIds?.Contains(movie.Id) == true)
                    .ToList();

            var eligible = selected.Where(movie => movie.Monitored)
                .Where(movie => movie.Runtime > 0 &&
                    _movieFiles.GetFilesByMovie(movie.Id)
                        .Any(file => file.Size > 0 && file.Quality?.Quality != null))
                .OrderBy(movie => movie.Id)
                .ToList();
            var total = eligible.Count;
            OptimizationRunControl.SetTotal("movie", runId, total);
            var grabbed = 0;
            var checkedCount = 0;
            var lastProgress = DateTime.MinValue;
            _logger.ProgressInfo(
                "OPTIMIZE_PROGRESS movies 0/{0} queued=0 title=Preparing", total);
            foreach (var movie in eligible)
            {
                if (OptimizationRunControl.ShouldStop("movie", runId))
                {
                    _logger.ProgressInfo(
                        "Movies Optimize stopped safely after {0} of {1} movies.",
                        checkedCount,
                        total);
                    break;
                }

                checkedCount++;
                var currentTitle = movie.Title;
                var errorsBefore = OptimizationRunControl.Read("movie")?.IndexerFailures ?? 0;
                try
                {
                    var releases = _search.Optimize(movie, message.MinimumSavingsPercent)
                        .GetAwaiter().GetResult();

                    // RSS/automatic search already decide eligibility before
                    // grabbing. Optimize must enforce the same invariant and
                    // retain the approved size-saving threshold all the way to
                    // completed-download import. Never queue an unflagged,
                    // wrong-movie or rejected response from a search provider.
                    var qualified = releases.Where(release =>
                        release?.DownloadAllowed == true &&
                        release.OptimizationMinimumSavingsPercent == message.MinimumSavingsPercent &&
                        release.Movie?.Id == movie.Id &&
                        release.Release != null);
                    var ranked = _prioritization.Prioritize(qualified)
                        .Where(release =>
                            release?.DownloadAllowed == true &&
                            release.OptimizationMinimumSavingsPercent == message.MinimumSavingsPercent &&
                            release.Movie?.Id == movie.Id &&
                            release.Release != null)
                        .ToList();
                    var errorsAfter = OptimizationRunControl.Read("movie")?.IndexerFailures ?? errorsBefore;
                    var failedIndexerRequests = Math.Max(0, errorsAfter - errorsBefore);
                    var partial = failedIndexerRequests > 0;
                    var trackedFiles = message.PreviewOnly
                        ? _movieFiles.GetFilesByMovie(movie.Id)
                            .Where(file => file.Size > 0)
                            .OrderBy(file => file.Id)
                            .ToList()
                        : null;
                    OptimizationRunControl.RecordSearch(
                        "movie",
                        runId,
                        currentTitle,
                        ranked.Count,
                        ranked.FirstOrDefault()?.Release?.Title,
                        partial ? "Incomplete: indexer error" :
                        ranked.Count > 0 ? "Eligible at scan time" : "No eligible release found",
                        trackedFiles?.Count == 1 ? trackedFiles[0].Size : null,
                        trackedFiles?.Count == 1 ? trackedFiles[0].RelativePath : null,
                        Math.Max(0, releases.Count - ranked.Count),
                        message.PreviewOnly ? ranked.Select(release => new OptimizationReleaseCandidate
                        {
                            Title = release.Release?.Title,
                            Indexer = release.Release?.Indexer,
                            Quality = release.ParsedMovieInfo?.Quality?.ToString(),
                            Protocol = release.Release?.DownloadProtocol.ToString(),
                            AdvertisedSizeBytes = release.Release?.Size > 0 ? release.Release.Size : null,
                            CustomFormatScore = release.CustomFormatScore
                        }) : null,
                        trackedFiles?.Count == 1 ? trackedFiles[0].Id.ToString() : null,
                        message.PreviewOnly
                            ? releases.Where(release => release != null && !ranked.Contains(release))
                                .SelectMany(release => release.Rejections != null && release.Rejections.Count > 0
                                    ? release.Rejections.Select(rejection => new OptimizationRejectedRelease
                                    {
                                        Title = release.Release?.Title,
                                        Indexer = release.Release?.Indexer,
                                        Code = rejection.Reason.ToString(),
                                        Reason = rejection.Message
                                    })
                                    : new[]
                                    {
                                        new OptimizationRejectedRelease
                                        {
                                            Title = release.Release?.Title,
                                            Indexer = release.Release?.Indexer,
                                            Code = "NotEligible",
                                            Reason = "Release did not meet the Movie Optimize candidate checks"
                                        }
                                    })
                            : null,
                        failedIndexerRequests,
                        OptimizationRunControl.FailedIndexersSince("movie", errorsBefore));
                    if (message.PreviewOnly)
                    {
                        if (ranked.Count > 0)
                        {
                            grabbed++;
                        }
                    }
                    else
                    {
                    var unavailableProtocols = new HashSet<DownloadProtocol>();

                    foreach (var release in ranked)
                    {
                        if (unavailableProtocols.Contains(release.Release.DownloadProtocol))
                        {
                            continue;
                        }

                        try
                        {
                            _downloads.DownloadReport(release, null)
                                .GetAwaiter().GetResult();
                            grabbed++;
                            break;
                        }
                        catch (ReleaseUnavailableException)
                        {
                            _logger.Debug("Unavailable optimized Movie release, trying next.");
                        }
                        catch (DownloadClientUnavailableException)
                        {
                            unavailableProtocols.Add(release.Release.DownloadProtocol);
                        }
                        catch (DownloadClientAuthenticationException)
                        {
                            unavailableProtocols.Add(release.Release.DownloadProtocol);
                        }
                    }
                    }
                }
                catch (Exception ex)
                {
                    OptimizationRunControl.RecordSearch(
                        "movie", runId, currentTitle, 0, null, "Indexer search failed");
                    _logger.Error(ex, "Movie optimization search failed for ID {0}", movie.Id);
                }

                OptimizationRunControl.Report("movie", runId, checkedCount, grabbed, movie.Title);
                if (checkedCount == total ||
                    DateTime.UtcNow - lastProgress >= TimeSpan.FromSeconds(1))
                {
                    _logger.ProgressInfo(
                        "OPTIMIZE_PROGRESS movies {0}/{1} queued={2} title={3}",
                        checkedCount,
                        total,
                        grabbed,
                        movie.Title);
                    lastProgress = DateTime.UtcNow;
                }
            }

            if (message.PreviewOnly)
            {
                _logger.ProgressInfo(
                    "Movies Optimize preview completed. Checked {0} movies; {1} had eligible releases; queued no downloads (minimum size saving {2}%).",
                    checkedCount,
                    grabbed,
                    message.MinimumSavingsPercent);
            }
            else
            {
                _logger.ProgressInfo(
                    "Movies Optimize completed. Checked {0} existing movies; queued {1} suitable releases (minimum size saving {2}%).",
                    checkedCount,
                    grabbed,
                    message.MinimumSavingsPercent);
            }
            }
            finally
            {
                OptimizationRunControl.End("movie", runId);
            }
        }
    }
}
