using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Exceptions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.Qualities;
using NLog;

namespace MediaVision.Core.IndexerSearch
{
    public class MovieSearchService : IExecute<MovieSearchCommand>
    {
        private readonly IMovieReleaseSearchService _releaseSearchService;
        private readonly IMovieReleasePrioritizationService _prioritizationService;
        private readonly IMovieDownloadService _downloadService;
        private readonly Logger _logger;

        public MovieSearchService(
            IMovieReleaseSearchService releaseSearchService,
            IMovieReleasePrioritizationService prioritizationService,
            IMovieDownloadService downloadService,
            Logger logger)
        {
            _releaseSearchService = releaseSearchService;
            _prioritizationService = prioritizationService;
            _downloadService = downloadService;
            _logger = logger;
        }

        public void Execute(MovieSearchCommand message)
        {
            foreach (var movieId in message.MovieIds
                                           .Where(id => id > 0)
                                           .Distinct())
            {
                try
                {
                    SearchAndGrab(movieId, message.Trigger == CommandTrigger.Manual)
                    .GetAwaiter()
                    .GetResult();
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Movie search failed for Movie ID {0}", movieId);
                }
            }
        }

        private async Task SearchAndGrab(
            int movieId,
            bool userInvokedSearch)
        {
            var releases = await _releaseSearchService.Search(
                movieId,
                userInvokedSearch,
                false);
            var allowed = releases.Where(release => release.DownloadAllowed).ToList();
            var prioritized = _prioritizationService.Prioritize(allowed);

            if (prioritized.Count == 0)
            {
                _logger.ProgressInfo(
                    "Movie search completed for Movie ID {0}. No allowed releases found.",
                    movieId);
                return;
            }

            var unavailableProtocols = new HashSet<DownloadProtocol>();

            foreach (var release in prioritized)
            {
                var protocol = release.Release.DownloadProtocol;

                if (unavailableProtocols.Contains(protocol))
                {
                    continue;
                }

                try
                {
                    await _downloadService.DownloadReport(release, null);

                    _logger.ProgressInfo(
                        "Movie search completed for Movie ID {0}. Grabbed {1}.",
                        movieId,
                        release.Release.Title);
                    return;
                }
                catch (ReleaseUnavailableException)
                {
                    _logger.Warn(
                        "Movie release '{0}' is no longer available; trying the next allowed release.",
                        release.Release.Title);
                }
                catch (DownloadClientUnavailableException ex)
                {
                    unavailableProtocols.Add(protocol);
                    _logger.Debug(
                        ex,
                        "Movie {0} download client unavailable; trying another protocol if available.",
                        protocol);
                }
                catch (DownloadClientAuthenticationException ex)
                {
                    unavailableProtocols.Add(protocol);
                    _logger.Debug(
                        ex,
                        "Movie {0} download client authentication failed; trying another protocol if available.",
                        protocol);
                }
                catch (Exception ex)
                {
                    _logger.Warn(
                        ex,
                        "Couldn't add Movie release '{0}' to the download queue; trying the next allowed release.",
                        release.Release.Title);
                }
            }

            _logger.ProgressInfo(
                "Movie search completed for Movie ID {0}. No release was grabbed.",
                movieId);
        }
    }
}
