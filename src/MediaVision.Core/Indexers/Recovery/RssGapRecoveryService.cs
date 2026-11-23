#pragma warning disable SA1117, SA1515
using System;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Core.Configuration;
using MediaVision.Core.Datastore;
using MediaVision.Core.Download;
using MediaVision.Core.IndexerSearch;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Queue;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.Indexers.Recovery
{
    // Triggered only by a genuine positive RSS coverage gap. Searches use the
    // existing manager-specific automatic-search providers and quality policy.
    // Disabled by default; no downloads are allowed without a second opt-in.
    public class RssGapRecoveryService : IHandleAsync<RssGapDetectedEvent>
    {
        private readonly IConfigService _seriesConfig;
        private readonly IMovieIndexerConfigService _movieConfig;
        private readonly IRssGapRecoveryStore _history;
        private readonly IEpisodeService _episodes;
        private readonly ISeriesService _series;
        private readonly IQueueService _seriesQueue;
        private readonly ISearchForReleases _seriesSearch;
        private readonly IProcessDownloadDecisions _seriesDownloads;
        private readonly IMovieService _movies;
        private readonly IMovieFileService _movieFiles;
        private readonly IMovieReleaseSearchService _movieSearch;
        private readonly IMovieReleasePrioritizationService _moviePriorities;
        private readonly IMovieDownloadService _movieDownloads;
        private readonly Logger _logger;

        public RssGapRecoveryService(
            IConfigService seriesConfig,
            IMovieIndexerConfigService movieConfig,
            IRssGapRecoveryStore history,
            IEpisodeService episodes,
            ISeriesService series,
            IQueueService seriesQueue,
            ISearchForReleases seriesSearch,
            IProcessDownloadDecisions seriesDownloads,
            IMovieService movies,
            IMovieFileService movieFiles,
            IMovieReleaseSearchService movieSearch,
            IMovieReleasePrioritizationService moviePriorities,
            IMovieDownloadService movieDownloads,
            Logger logger)
        {
            _seriesConfig = seriesConfig;
            _movieConfig = movieConfig;
            _history = history;
            _episodes = episodes;
            _series = series;
            _seriesQueue = seriesQueue;
            _seriesSearch = seriesSearch;
            _seriesDownloads = seriesDownloads;
            _movies = movies;
            _movieFiles = movieFiles;
            _movieSearch = movieSearch;
            _moviePriorities = moviePriorities;
            _movieDownloads = movieDownloads;
            _logger = logger;
        }

        public void HandleAsync(RssGapDetectedEvent message)
        {
            Recover(message).GetAwaiter().GetResult();
        }

        private async Task Recover(RssGapDetectedEvent message)
        {
            if (message == null || message.IndexerId <= 0 ||
                message.GapEndUtc <= message.GapStartUtc)
            {
                return;
            }

            // Fetch settings only from the affected manager. Neither may use
            // the other's enabled flag, limits, clients, or indexer selection.
            var config = message.Movie ? _movieConfig.GetConfig() : null;
            var enabled = message.Movie
                ? config.AutoRssGapRecovery
                : _seriesConfig.AutoRssGapRecovery;
            if (!enabled)
            {
                return;
            }

            var maxSearches = Math.Clamp(message.Movie
                ? config.RssGapRecoveryMaxSearches
                : _seriesConfig.RssGapRecoveryMaxSearches, 1, 25);
            var cooldown = Math.Clamp(message.Movie
                ? config.RssGapRecoveryCooldownMinutes
                : _seriesConfig.RssGapRecoveryCooldownMinutes, 15, 1440);
            var autoGrab = message.Movie
                ? config.RssGapRecoveryAutoGrab
                : _seriesConfig.RssGapRecoveryAutoGrab;

            // Hard guard for unreliable dates and historical outages.
            if (message.GapEndUtc < DateTime.UtcNow.AddHours(-24) ||
                message.GapStartUtc > DateTime.UtcNow.AddMinutes(5))
            {
                return;
            }

            int? runId;
            try
            {
                runId = _history.TryBegin(message.Movie, message.IndexerId,
                    message.IndexerName, message.GapStartUtc, message.GapEndUtc, cooldown);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "RSS gap recovery could not acquire its manager-owned history lock.");
                return;
            }

            if (!runId.HasValue)
            {
                // A recent recovery (even for another indexer) already ran
                // within this manager's configured global cooldown.
                return;
            }

            var searched = 0;
            var found = 0;
            var queued = 0;
            var errors = 0;
            try
            {
                if (message.Movie)
                {
                    await RecoverMovies(maxSearches, autoGrab, message.GapStartUtc,
                        value => searched += value,
                        value => found += value,
                        value => queued += value,
                        () => errors++);
                }
                else
                {
                    await RecoverSeries(maxSearches, autoGrab, message.GapStartUtc,
                        value => searched += value,
                        value => found += value,
                        value => queued += value,
                        () => errors++);
                }

                _history.Finish(message.Movie, runId.Value, errors == 0 ? "completed" : "failed",
                    searched, found, queued, errors > 0 ? errors + " search requests failed" : "");
                _logger.Info(
                    "RSS gap recovery {0} completed for indexer {1}: {2} searches, {3} eligible releases, {4} grabbed, {5} failures.",
                    message.Movie ? "Movies" : "Series",
                    message.IndexerName,
                    searched,
                    found,
                    queued,
                    errors);
            }
            catch (Exception ex)
            {
                // Failure details should not expose titles, URLs, credentials
                // or provider responses in the manager's activity record.
                _history.Finish(message.Movie, runId.Value, "failed", searched, found, queued,
                    ex.GetType().Name);
                _logger.Warn(ex, "RSS gap recovery failed in {0} manager.",
                    message.Movie ? "Movies" : "Series");
            }
        }

        private async Task RecoverSeries(
            int maxSearches, bool autoGrab, DateTime gapStart,
            Action<int> countSearch, Action<int> countFound,
            Action<int> countQueued, Action countError)
        {
            var now = DateTime.UtcNow;
            var cutoff = gapStart.AddDays(-14) > now.AddDays(-30)
                ? gapStart.AddDays(-14) : now.AddDays(-30);
            // Fetch a bounded page and exclude already-queued or unverified
            // episode identities. Never search unmonitored/future episodes.
            var paging = new PagingSpec<Episode>
            {
                Page = 1,
                PageSize = 500,
                SortKey = "AirDateUtc",
                SortDirection = SortDirection.Descending
            };
            paging.FilterExpressions.Add(episode =>
                episode.Monitored && episode.Series.Monitored &&
                episode.EpisodeFileId == 0 &&
                episode.AirDateUtc.HasValue &&
                episode.AirDateUtc.Value <= now &&
                episode.AirDateUtc.Value >= cutoff);

            var queuedIds = _seriesQueue.GetQueue()
                .Where(item => item.Episodes != null)
                .SelectMany(item => item.Episodes.Select(episode => episode.Id))
                .ToHashSet();
            var candidates = _episodes.EpisodesWithoutFiles(paging, false).Records
                .Where(episode => episode.EpisodeNumber > 0 &&
                    !episode.UnverifiedSceneNumbering && !queuedIds.Contains(episode.Id) &&
                    (episode.TvdbId > 0 ||
                     ImdbEpisodeAvailability.IsConfirmedImdbEpisode(
                         episode, _series.GetSeries(episode.SeriesId))))
                .Take(maxSearches).ToList();

            foreach (var episode in candidates)
            {
                // A setting can be turned off while a recovery is active.
                if (!_seriesConfig.AutoRssGapRecovery)
                {
                    break;
                }

                countSearch(1);
                try
                {
                    var decisions = await _seriesSearch.EpisodeSearch(episode, false, false);
                    countFound(decisions.Count(decision => decision.Approved));
                    if (autoGrab && _seriesConfig.RssGapRecoveryAutoGrab)
                    {
                        var processed = await _seriesDownloads.ProcessDecisions(decisions);
                        countQueued(processed.Grabbed.Count);
                    }
                }
                catch (Exception ex)
                {
                    countError();
                    _logger.Debug(ex, "RSS gap Series episode search failed.");
                }
            }
        }

        private async Task RecoverMovies(
            int maxSearches, bool autoGrab, DateTime gapStart,
            Action<int> countSearch, Action<int> countFound,
            Action<int> countQueued, Action countError)
        {
            var now = DateTime.UtcNow;
            var cutoff = gapStart.AddDays(-30) > now.AddDays(-60)
                ? gapStart.AddDays(-30) : now.AddDays(-60);
            var candidates = _movies.GetAllMovies()
                .Where(movie => movie.Monitored && movie.IsAvailable() &&
                    (!string.IsNullOrWhiteSpace(movie.ImdbId) || movie.TmdbId > 0) &&
                    (movie.Added >= cutoff || movie.GetReleaseDate() >= cutoff))
                .OrderByDescending(movie => movie.GetReleaseDate())
                .Take(maxSearches * 4)
                .Where(movie => _movieFiles.GetFilesByMovie(movie.Id).Count == 0)
                .Take(maxSearches).ToList();

            foreach (var movie in candidates)
            {
                if (!_movieConfig.GetConfig().AutoRssGapRecovery)
                {
                    break;
                }

                countSearch(1);
                try
                {
                    var results = await _movieSearch.Search(movie, false, false);
                    var eligible = results.Where(result => result.DownloadAllowed).ToList();
                    countFound(eligible.Count);

                    if (autoGrab && _movieConfig.GetConfig().RssGapRecoveryAutoGrab)
                    {
                        foreach (var release in _moviePriorities.Prioritize(eligible))
                        {
                            try
                            {
                                await _movieDownloads.DownloadReport(release, null);
                                countQueued(1);
                                break; // Exactly one successful grab per Movie.
                            }
                            catch (Exception ex)
                            {
                                _logger.Debug(ex, "RSS gap Movie download was not accepted.");
                                countError();
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    countError();
                    _logger.Debug(ex, "RSS gap Movie search failed.");
                }
            }
        }
    }
}
