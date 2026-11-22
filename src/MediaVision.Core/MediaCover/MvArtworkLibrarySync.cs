#pragma warning disable SA1503, SA1501, SA1519, SA1107, SA1513
#pragma warning disable SA1117, SA1515
using System;
using System.Collections.Generic;
using System.Linq;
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
        private Task _worker;
        private Task _titleRepairWorker;
        private bool _syncQueued;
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
                await Task.Delay(TimeSpan.FromSeconds(20));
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
            var requested = false;
            var automatic = false;
            foreach (var manager in new[] { "series", "movie" })
            {
                if (manager == "series" ? !_client.SeriesSelected : !_client.MoviesSelected)
                    continue;

                var status = _client.GetLibrarySyncState(manager);
                if (status == null)
                    continue;

                _lastSeenSyncRequests.TryGetValue(manager, out var previous);
                if (status.RequestId > previous)
                {
                    _lastSeenSyncRequests[manager] = status.RequestId;
                    requested = true;
                }

                automatic |= status.AutoSync;
            }

            if (requested || (automatic && DateTime.UtcNow - _lastAutomaticSync >= TimeSpan.FromMinutes(15)))
            {
                _lastAutomaticSync = DateTime.UtcNow;
                RequestSync();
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
            if (!_client.SeriesSelected && !_client.MoviesSelected)
            {
                return;
            }

            lock (_gate)
            {
                // A second manager may be enabled while a long Series sync is
                // already running. Preserve that Save request instead of
                // silently dropping it.
                _syncQueued = true;
                if (_worker == null)
                {
                    _worker = Task.Run(DrainSyncQueue);
                }
            }
        }

        // The test assembly is an explicit friend assembly. This only
        // observes queued background work; it never triggers new requests.
        internal async Task WaitForQueuedSyncForTests()
        {
            while (true)
            {
                Task active;
                lock (_gate)
                {
                    active = _worker;
                }

                if (active == null)
                {
                    return;
                }

                await active;
            }
        }

        private async Task DrainSyncQueue()
        {
            while (true)
            {
                lock (_gate)
                {
                    if (!_syncQueued)
                    {
                        _worker = null;
                        return;
                    }

                    _syncQueued = false;
                }

                try
                {
                    await SyncExistingLibraryAsync();
                    BeginAutomaticTitleRepairIfNeeded();
                }
                catch (Exception ex)
                {
                    // Optional artwork must never block the main application.
                    _logger.Warn(ex, "Optional MVArtwork library sync interrupted; save the manager source to retry.");
                }
            }
        }

        internal async Task SyncExistingLibraryAsync()
        {
            // Bounded per-item retries resume at the failed item. Never redo
            // 1500 already-registered movies after one transient HTTP 503.
            // A persistently unavailable component stops only the current
            // manager, leaving the other manager independent.
            if (_client.SeriesSelected)
            {
                try
                {
                    var seriesLibrary = _seriesService.GetAllSeries().ToList();
                    if (!_seriesTitlesRepaired)
                    {
                        _seriesTitlesRepaired = TryBackfillTitles(
                            "series", seriesLibrary.Select(item =>
                                new MvArtworkTitle(item.Id, item.Title)));
                    }

                    var complete = true;
                    foreach (var series in seriesLibrary)
                    {
                        if (!await TryRegisterWithRetry(() => RegisterSeries(series), "Series"))
                        {
                            complete = false;
                            break;
                        }
                    }

                    if (complete && seriesLibrary.Count > 0)
                    {
                        var snapshot = new List<MvArtworkIdentity>();
                        foreach (var series in seriesLibrary)
                        {
                            if (series.Id <= 0) { complete = false; break; }
                            snapshot.Add(new MvArtworkIdentity("series", series.Id, -1));
                            if (series.Seasons != null)
                                foreach (var season in series.Seasons)
                                    if (season.SeasonNumber >= 0)
                                        snapshot.Add(new MvArtworkIdentity("season", series.Id, season.SeasonNumber));
                        }
                        if (complete)
                            _client.PublishLibrarySnapshot("series", snapshot);
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Optional Series artwork sync unavailable");
                }
            }

            if (_client.MoviesSelected)
            {
                try
                {
                    var movieLibrary = _movieService.GetAllMovies().ToList();
                    if (!_movieTitlesRepaired)
                    {
                        _movieTitlesRepaired = TryBackfillTitles(
                            "movie", movieLibrary.Select(item =>
                                new MvArtworkTitle(item.Id, item.Title)));
                    }

                    var complete = true;
                    foreach (var movie in movieLibrary)
                    {
                        if (!await TryRegisterWithRetry(() => _client.RegisterMovie(movie), "Movies"))
                        {
                            complete = false;
                            break;
                        }
                    }

                    if (complete && movieLibrary.Count > 0 &&
                        movieLibrary.All(movie => movie.Id > 0))
                    {
                        var snapshot = movieLibrary.Select(movie =>
                            new MvArtworkIdentity("movie", movie.Id, -1)).ToList();
                        _client.PublishLibrarySnapshot("movie", snapshot);
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Optional Movies artwork sync unavailable");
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

        private async Task<bool> TryRegisterWithRetry(Func<bool> register, string manager)
        {
            const int maxAttempts = 3;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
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

                if (attempt < maxAttempts)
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
