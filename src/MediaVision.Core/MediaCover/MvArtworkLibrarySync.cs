#pragma warning disable SA1503, SA1501, SA1519, SA1107, SA1513
#pragma warning disable SA1117, SA1515
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Tv;
using MediaVision.Core.Tv.Events;
using NLog;

namespace MediaVision.Core.MediaCover
{
    public interface IMvArtworkLibrarySync
    {
        void RequestSync();
    }

    // Read existing LIBRARY RECORDS ONLY (never media files) and submit
    // manager-scoped poster IDs to the optional independent add-on. A missing
    // component must not block app startup, imports, refreshes or metadata.
    public class MvArtworkLibrarySync :
        IMvArtworkLibrarySync,
        IHandleAsync<ApplicationStartedEvent>,
        IHandleAsync<SeriesUpdatedEvent>,
        IHandleAsync<MovieAddedEvent>
    {
        private readonly IMvArtworkClient _client;
        private readonly ISeriesService _seriesService;
        private readonly IMovieService _movieService;
        private readonly Logger _logger;
        private readonly Func<TimeSpan, Task> _retryDelay;
        private readonly object _gate = new();
        private readonly Dictionary<string, int> _lastSeenSyncRequests = new();
        private readonly Dictionary<string, int> _lastStopIds = new();
        private readonly DateTime _startUtc = DateTime.UtcNow;
        private Task _worker;
        private Task _titleRepairWorker;
        private bool _syncQueued;
        private bool _pendingSeries;
        private bool _pendingMovies;
        private CancellationTokenSource _activeSeriesCancellation;
        private CancellationTokenSource _activeMoviesCancellation;
        private bool _seriesTitlesRepaired;
        private bool _movieTitlesRepaired;
        private Task _syncMonitor;
        private DateTime _lastAutomaticSync = DateTime.UtcNow;

        public MvArtworkLibrarySync(IMvArtworkClient client,
                                    ISeriesService seriesService,
                                    IMovieService movieService,
                                    Logger logger)
            : this(client, seriesService, movieService, logger, Task.Delay)
        {
        }

        // Unit tests can inject an immediate delay. Production uses bounded,
        // asynchronous backoff; it never blocks the UI or metadata refresh.
        internal MvArtworkLibrarySync(IMvArtworkClient client,
                                      ISeriesService seriesService,
                                      IMovieService movieService,
                                      Logger logger,
                                      Func<TimeSpan, Task> retryDelay)
        {
            _client = client;
            _seriesService = seriesService;
            _movieService = movieService;
            _logger = logger;
            _retryDelay = retryDelay;
        }

        public void HandleAsync(ApplicationStartedEvent message)
        {
            RequestSync();
            lock (_gate)
            {
                if (_syncMonitor == null)
                    _syncMonitor = Task.Run(MonitorLibrarySyncRequests);
            }
        }

        private async Task MonitorLibrarySyncRequests()
        {
            // The independently configured Series and Movie managers can
            // point to different API instances. Check BOTH request counters.
            while (true)
            {
                // Five-second polling also makes Stop Sync responsive.
                await Task.Delay(TimeSpan.FromSeconds(5));
                try
                {
                    CheckLibrarySyncRequests();
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Optional MVArtwork Auto Sync check unavailable.");
                }
            }
        }

        internal void CheckLibrarySyncRequestsForTests()
        {
            CheckLibrarySyncRequests();
        }

        private void CheckLibrarySyncRequests()
        {
            var pendingSeries = false;
            var pendingMovies = false;
            var autoSeries = false;
            var autoMovies = false;
            var stopped = false;
            foreach (var manager in new[] { "series", "movie" })
            {
                if (manager == "series" ? !_client.SeriesSelected : !_client.MoviesSelected)
                    continue;

                var status = _client.GetLibrarySyncState(manager);
                if (status == null)
                    continue;

                _lastStopIds.TryGetValue(manager, out var previousStop);
                // Ignore a persisted Stop from before this Core service
                // started, but honor new operator Stop requests immediately.
                var stopAfterStart = DateTime.TryParse(status.StopAt,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var stoppedAt) && stoppedAt.ToUniversalTime() >= _startUtc;
                var managerStopped = status.StopId > previousStop && stopAfterStart;
                _lastStopIds[manager] = Math.Max(previousStop, status.StopId);
                if (managerStopped)
                {
                    _lastStopIds[manager] = status.StopId;
                    lock (_gate)
                    {
                        if (manager == "series")
                        {
                            _pendingSeries = false;
                            _activeSeriesCancellation?.Cancel();
                        }
                        else
                        {
                            _pendingMovies = false;
                            _activeMoviesCancellation?.Cancel();
                        }
                        _syncQueued = _pendingSeries || _pendingMovies;
                    }
                    stopped = true;
                }

                var requestedId = status.RequestedId >= 0 ? status.RequestedId : status.RequestId;
                _lastSeenSyncRequests.TryGetValue(manager, out var previousRequest);
                if (requestedId > previousRequest)
                {
                    _lastSeenSyncRequests[manager] = requestedId;
                    if (!managerStopped)
                    {
                        if (manager == "series") pendingSeries = true;
                        else pendingMovies = true;
                    }
                }

                if (manager == "series") autoSeries = status.AutoSync;
                else autoMovies = status.AutoSync;
            }

            if (pendingSeries || pendingMovies)
            {
                QueueSync(pendingSeries, pendingMovies);
            }
            else if (!stopped && (autoSeries || autoMovies) &&
                     DateTime.UtcNow - _lastAutomaticSync >= TimeSpan.FromMinutes(15))
            {
                _lastAutomaticSync = DateTime.UtcNow;
                QueueSync(autoSeries, autoMovies);
            }
        }

        public void HandleAsync(SeriesUpdatedEvent message)
        {
            if (_client.SeriesSelected && message.Series?.Id > 0)
            {
                _ = Task.Run(() => RegisterSeries(message.Series));
            }
        }

        public void HandleAsync(MovieAddedEvent message)
        {
            if (_client.MoviesSelected && message.Movie?.Id > 0)
            {
                _ = Task.Run(() => _client.RegisterMovie(message.Movie));
            }
        }

        public void RequestSync()
        {
            QueueSync(_client.SeriesSelected, _client.MoviesSelected);
        }

        private void QueueSync(bool series, bool movies)
        {
            if (!series && !movies)
                return;

            lock (_gate)
            {
                // A concurrent manager request must not be dropped during a
                // running sync; keep the two manager queues independent.
                _pendingSeries |= series;
                _pendingMovies |= movies;
                _syncQueued = true;
                if (_worker == null)
                    _worker = Task.Run(DrainSyncQueue);
            }
        }

        // Tests observe queued background work without starting any new job.
        internal async Task WaitForQueuedSyncForTests()
        {
            while (true)
            {
                Task active;
                lock (_gate)
                    active = _worker;
                if (active == null)
                    return;
                await active;
            }
        }

        private async Task DrainSyncQueue()
        {
            while (true)
            {
                bool series;
                bool movies;
                CancellationTokenSource seriesSource;
                CancellationTokenSource movieSource;
                lock (_gate)
                {
                    if (!_syncQueued)
                    {
                        _worker = null;
                        return;
                    }

                    series = _pendingSeries;
                    movies = _pendingMovies;
                    _pendingSeries = false;
                    _pendingMovies = false;
                    _syncQueued = false;
                    seriesSource = new CancellationTokenSource();
                    movieSource = new CancellationTokenSource();
                    _activeSeriesCancellation = seriesSource;
                    _activeMoviesCancellation = movieSource;
                }

                try
                {
                    await SyncExistingLibraryAsync(series, movies, seriesSource.Token, movieSource.Token);
                    if (!seriesSource.IsCancellationRequested &&
                        !movieSource.IsCancellationRequested)
                    {
                        BeginAutomaticTitleRepairIfNeeded();
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Optional MVArtwork sync interrupted; existing library and posters unchanged.");
                }
                finally
                {
                    lock (_gate)
                    {
                        if (ReferenceEquals(_activeSeriesCancellation, seriesSource))
                            _activeSeriesCancellation = null;
                        if (ReferenceEquals(_activeMoviesCancellation, movieSource))
                            _activeMoviesCancellation = null;
                    }
                    seriesSource.Dispose();
                    movieSource.Dispose();
                }
            }
        }

        internal async Task SyncExistingLibraryAsync(bool includeSeries = true,
                                                     bool includeMovies = true,
                                                     CancellationToken seriesCancellation = default,
                                                     CancellationToken movieCancellation = default)
        {
            // The count is actual acknowledged registrations, including
            // individual season records, NOT estimated file downloads.
            if (includeSeries && _client.SeriesSelected)
            {
                var started = DateTime.UtcNow;
                var runId = Guid.NewGuid().ToString("N");
                var requestId = _client.GetLibrarySyncState("series")?.RequestedId ?? 0;
                var processed = 0;
                var failures = 0;
                var total = 0;
                var lastReported = DateTime.MinValue;

                void Report(string state, string stage, bool force = false)
                {
                    if (!force && processed % 25 != 0 &&
                        DateTime.UtcNow - lastReported < TimeSpan.FromSeconds(3))
                        return;
                    lastReported = DateTime.UtcNow;
                    _client.PublishLibraryProgress("series",
                        new MvArtworkProgress(runId, requestId, state, stage,
                                              processed, total, failures, started));
                }

                try
                {
                    var library = _seriesService.GetAllSeries().ToList();
                    total = library.Sum(item => 1 + (item.Seasons?.Count(
                        season => season.SeasonNumber >= 0) ?? 0));
                    Report("running", "Preparing Series titles", true);
                    if (!_seriesTitlesRepaired)
                    {
                        _seriesTitlesRepaired = TryBackfillTitles(
                            "series", library.Select(item =>
                                new MvArtworkTitle(item.Id, item.Title)));
                    }

                    var complete = total > 0;
                    foreach (var series in library)
                    {
                        if (seriesCancellation.IsCancellationRequested)
                            break;
                        if (!await TryRegisterWithRetry(
                            () => _client.RegisterSeries(series), "Series", seriesCancellation))
                        {
                            if (!seriesCancellation.IsCancellationRequested) failures++;
                            complete = false;
                            break;
                        }

                        processed++;
                        Report("running", "Registering Series");
                        if (series.Seasons != null)
                        {
                            foreach (var season in series.Seasons.Where(item => item.SeasonNumber >= 0))
                            {
                                if (seriesCancellation.IsCancellationRequested)
                                    break;
                                if (!await TryRegisterWithRetry(
                                    () => _client.RegisterSeason(series, season),
                                    "Series seasons", seriesCancellation))
                                {
                                    if (!seriesCancellation.IsCancellationRequested) failures++;
                                    complete = false;
                                    break;
                                }

                                processed++;
                                Report("running", "Registering seasons");
                            }
                        }

                        if (!complete || seriesCancellation.IsCancellationRequested)
                            break;
                    }

                    if (seriesCancellation.IsCancellationRequested)
                    {
                        Report("cancelled", "Series synchronization cancelled", true);
                    }
                    else
                    {
                    if (complete && processed == total)
                    {
                        // Never replace a prior complete snapshot with a
                        // partial/failed/cancelled manager scan.
                        var snapshot = new List<MvArtworkIdentity>();
                        foreach (var series in library)
                        {
                            if (series.Id <= 0) { complete = false; break; }
                            snapshot.Add(new MvArtworkIdentity("series", series.Id, -1));
                            if (series.Seasons != null)
                                foreach (var season in series.Seasons)
                                    if (season.SeasonNumber >= 0)
                                        snapshot.Add(new MvArtworkIdentity(
                                            "season", series.Id, season.SeasonNumber));
                        }
                        if (complete)
                        {
                            Report("running", "Publishing verified Series snapshot", true);
                            complete = _client.PublishLibrarySnapshotForRequest(
                                "series", snapshot, requestId);
                        }
                    }

                    Report(complete ? "complete" : "failed",
                           complete ? "Series snapshot acknowledged"
                                    : "Series synchronization incomplete", true);
                    }
                }
                catch (Exception ex)
                {
                    failures++;
                    _logger.Debug(ex, "Optional Series artwork sync unavailable");
                    Report("failed", "Series synchronization interrupted", true);
                }
            }

            if (includeMovies && _client.MoviesSelected && !movieCancellation.IsCancellationRequested)
            {
                var started = DateTime.UtcNow;
                var runId = Guid.NewGuid().ToString("N");
                var requestId = _client.GetLibrarySyncState("movie")?.RequestedId ?? 0;
                var processed = 0;
                var failures = 0;
                var total = 0;
                var lastReported = DateTime.MinValue;

                void Report(string state, string stage, bool force = false)
                {
                    if (!force && processed % 25 != 0 &&
                        DateTime.UtcNow - lastReported < TimeSpan.FromSeconds(3))
                        return;
                    lastReported = DateTime.UtcNow;
                    _client.PublishLibraryProgress("movie",
                        new MvArtworkProgress(runId, requestId, state, stage,
                                              processed, total, failures, started));
                }

                try
                {
                    var library = _movieService.GetAllMovies().ToList();
                    total = library.Count;
                    Report("running", "Preparing Movie titles", true);
                    if (!_movieTitlesRepaired)
                    {
                        _movieTitlesRepaired = TryBackfillTitles(
                            "movie", library.Select(item =>
                                new MvArtworkTitle(item.Id, item.Title)));
                    }

                    var complete = total > 0;
                    foreach (var movie in library)
                    {
                        if (movieCancellation.IsCancellationRequested)
                            break;
                        if (!await TryRegisterWithRetry(
                            () => _client.RegisterMovie(movie), "Movies", movieCancellation))
                        {
                            if (!movieCancellation.IsCancellationRequested) failures++;
                            complete = false;
                            break;
                        }

                        processed++;
                        Report("running", "Registering Movies");
                    }

                    if (movieCancellation.IsCancellationRequested)
                    {
                        Report("cancelled", "Movie synchronization cancelled", true);
                        return;
                    }

                    if (complete && processed == total && library.All(movie => movie.Id > 0))
                    {
                        var snapshot = library.Select(movie =>
                            new MvArtworkIdentity("movie", movie.Id, -1)).ToList();
                        Report("running", "Publishing verified Movies snapshot", true);
                        complete = _client.PublishLibrarySnapshotForRequest(
                            "movie", snapshot, requestId);
                    }
                    else
                    {
                        complete = false;
                    }

                    Report(complete ? "complete" : "failed",
                           complete ? "Movie snapshot acknowledged"
                                    : "Movie synchronization incomplete", true);
                }
                catch (Exception ex)
                {
                    failures++;
                    _logger.Debug(ex, "Optional Movies artwork sync unavailable");
                    Report("failed", "Movie synchronization interrupted", true);
                }
            }
        }

        private bool TryBackfillTitles(string manager, IEnumerable<MvArtworkTitle> library)
        {
            // This is an independent, optional optimization for previously
            // downloaded artwork. A component that doesn't yet support the
            // endpoint must not block the existing registration workflow.
            var batch = new List<MvArtworkTitle>(200);
            foreach (var item in library)
            {
                if (item.Id <= 0 || string.IsNullOrWhiteSpace(item.Title) ||
                    item.Title.Length > 300 || item.Title.Any(char.IsControl))
                {
                    continue;
                }

                batch.Add(item);
                if (batch.Count == 200)
                {
                    if (!_client.BackfillTitles(manager, batch))
                    {
                        return false;
                    }

                    batch = new List<MvArtworkTitle>(200);
                }
            }

            return batch.Count == 0 || _client.BackfillTitles(manager, batch);
        }

        private void BeginAutomaticTitleRepairIfNeeded()
        {
            lock (_gate)
            {
                if (_titleRepairWorker is null &&
                    ((_client.SeriesSelected && !_seriesTitlesRepaired) ||
                     (_client.MoviesSelected && !_movieTitlesRepaired)))
                {
                    // A separately upgraded MVArtwork component may become
                    // available AFTER Media Vision starts. No UI button,
                    // settings resave, app restart or full poster re-scan is
                    // required. Backfill only library display titles.
                    _titleRepairWorker = Task.Run(RetryMissingTitlesAsync);
                }
            }
        }

        private async Task RetryMissingTitlesAsync()
        {
            try
            {
                while ((_client.SeriesSelected && !_seriesTitlesRepaired) ||
                       (_client.MoviesSelected && !_movieTitlesRepaired))
                {
                    // Hard bounded cadence: unlike registration retries this
                    // must never spin under a mocked immediate test delay.
                    await Task.Delay(TimeSpan.FromMinutes(10));

                    if (_client.SeriesSelected && !_seriesTitlesRepaired)
                    {
                        try
                        {
                            _seriesTitlesRepaired = TryBackfillTitles(
                                "series", _seriesService.GetAllSeries().Select(series =>
                                    new MvArtworkTitle(series.Id, series.Title)));
                        }
                        catch (Exception ex)
                        {
                            _logger.Debug(ex, "Optional automatic Series artwork title repair unavailable");
                        }
                    }

                    if (_client.MoviesSelected && !_movieTitlesRepaired)
                    {
                        try
                        {
                            _movieTitlesRepaired = TryBackfillTitles(
                                "movie", _movieService.GetAllMovies().Select(movie =>
                                    new MvArtworkTitle(movie.Id, movie.Title)));
                        }
                        catch (Exception ex)
                        {
                            _logger.Debug(ex, "Optional automatic Movies artwork title repair unavailable");
                        }
                    }
                }
            }
            finally
            {
                lock (_gate)
                {
                    _titleRepairWorker = null;
                }
            }
        }

        private async Task<bool> TryRegisterWithRetry(Func<bool> register, string manager,
                                                      CancellationToken cancellation = default)
        {
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                if (cancellation.IsCancellationRequested)
                    return false;
                try
                {
                    if (register())
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Optional {0} artwork registration unavailable", manager);
                }

                if (attempt < maxAttempts && !cancellation.IsCancellationRequested)
                {
                    await _retryDelay(TimeSpan.FromSeconds(5 * attempt));
                }
            }

            _logger.Warn(
                "Optional {0} MVArtwork registration paused after {1} bounded failures. Existing library, media and posters are unchanged; save the source settings to retry.",
                manager,
                maxAttempts);
            return false;
        }

        private bool RegisterSeries(Series series)
        {
            if (!_client.RegisterSeries(series))
            {
                return false;
            }

            if (series.Seasons != null)
            {
                foreach (var season in series.Seasons)
                {
                    if (!_client.RegisterSeason(series, season))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
