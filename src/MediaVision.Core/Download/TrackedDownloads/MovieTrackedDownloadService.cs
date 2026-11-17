using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Core.Download.History;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Download.TrackedDownloads
{
    public interface IMovieTrackedDownloadService
    {
        MovieTrackedDownload Find(int downloadClientId, string downloadId);
        MovieTrackedDownload Find(string downloadId);
        void StopTracking(int downloadClientId, string downloadId);
        MovieTrackedDownload TrackDownload(MovieDownloadClientDefinition downloadClient, DownloadClientItem downloadItem);
        List<MovieTrackedDownload> GetTrackedDownloads();
        void UpdateTrackable(List<MovieTrackedDownload> trackedDownloads);
    }

    public class MovieTrackedDownloadService : IMovieTrackedDownloadService,
                                               IHandle<MovieDeletedEvent>
    {
        private readonly IDownloadHistoryService _downloadHistoryService;
        private readonly IMovieService _movieService;
        private readonly IMovieParsingService _movieParsingService;
        private readonly Logger _logger;
        private readonly ICached<MovieTrackedDownload> _cache;

        public MovieTrackedDownloadService(
            IDownloadHistoryService downloadHistoryService,
            IMovieService movieService,
            IMovieParsingService movieParsingService,
            ICacheManager cacheManager,
            Logger logger)
        {
            _downloadHistoryService = downloadHistoryService;
            _movieService = movieService;
            _movieParsingService = movieParsingService;
            _logger = logger;
            _cache = cacheManager.GetCache<MovieTrackedDownload>(GetType());
        }

        private static string CacheKey(int downloadClientId, string downloadId)
        {
            return $"{downloadClientId}:{downloadId}";
        }

        public MovieTrackedDownload Find(int downloadClientId, string downloadId)
        {
            return _cache.Find(CacheKey(downloadClientId, downloadId));
        }

        public MovieTrackedDownload Find(string downloadId)
        {
            // Manual import only knows a download ID; an ambiguous Movie match must fail closed.
            var matches = _cache.Values
                .Where(item => string.Equals(
                    item.DownloadItem?.DownloadId, downloadId, StringComparison.Ordinal))
                .Take(2)
                .ToList();

            return matches.Count == 1 ? matches[0] : null;
        }

        public void StopTracking(int downloadClientId, string downloadId)
        {
            _cache.Remove(CacheKey(downloadClientId, downloadId));
        }

        public MovieTrackedDownload TrackDownload(MovieDownloadClientDefinition downloadClient, DownloadClientItem downloadItem)
        {
            var existing = Find(downloadClient.Id, downloadItem.DownloadId);
            var trackedDownload = existing ?? new MovieTrackedDownload
            {
                DownloadClient = downloadClient.Id,
                Protocol = downloadClient.Protocol
            };

            trackedDownload.DownloadItem = downloadItem;
            trackedDownload.IsTrackable = true;

            try
            {
                var downloadHistory = _downloadHistoryService.GetLatestMovieDownloadHistoryItem(downloadItem.DownloadId, downloadClient.Id);

                if (downloadHistory != null)
                {
                    trackedDownload.State = GetStateFromHistory(downloadHistory.EventType);
                    trackedDownload.Indexer = downloadHistory.Data?.GetValueOrDefault("Indexer");
                    trackedDownload.Added = downloadHistory.Date;

                    if (downloadHistory.MovieId > 0)
                    {
                        var movie = _movieService.GetMovie(downloadHistory.MovieId);
                        trackedDownload.RemoteMovie = BuildRemoteMovie(movie, downloadItem.Title, downloadHistory);
                    }
                }

                if (trackedDownload.RemoteMovie?.Movie == null)
                {
                    trackedDownload.RemoteMovie = _movieParsingService.ParseAndMap(downloadItem.Title);
                }

                if (trackedDownload.RemoteMovie?.Movie == null)
                {
                    _logger.Trace("No local Movie found for Movie download '{0}'", downloadItem.Title);
                    trackedDownload.Warn("Unable to match Movie download to a local Movie");
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Failed to resolve Movie download '{0}'", downloadItem.Title);
                trackedDownload.Warn("Unable to resolve Movie download identity");
            }

            _cache.Set(CacheKey(downloadClient.Id, downloadItem.DownloadId), trackedDownload);
            return trackedDownload;
        }

        public List<MovieTrackedDownload> GetTrackedDownloads()
        {
            return _cache.Values.ToList();
        }

        public void UpdateTrackable(List<MovieTrackedDownload> trackedDownloads)
        {
            var activeIds = trackedDownloads
                .Select(item => CacheKey(item.DownloadClient, item.DownloadItem.DownloadId))
                .ToHashSet(StringComparer.Ordinal);

            foreach (var trackedDownload in _cache.Values.Where(item => !activeIds.Contains(CacheKey(item.DownloadClient, item.DownloadItem.DownloadId))))
            {
                trackedDownload.IsTrackable = false;
            }
        }

        private RemoteMovie BuildRemoteMovie(Movie movie, string title, DownloadHistory history)
        {
            var remoteMovie = _movieParsingService.ParseAndMap(title, movie.ImdbId) ?? new RemoteMovie();
            remoteMovie.Movie = movie;
            remoteMovie.Release ??= history.Release ?? new ReleaseInfo();
            remoteMovie.Release.Title ??= history.SourceTitle;
            remoteMovie.Release.Indexer = history.Data?.GetValueOrDefault("Indexer");
            remoteMovie.Release.IndexerId = history.IndexerId;

            // EmbeddedDocumentConverter serializes dictionary keys in
            // camelCase. Retain compatibility with older PascalCase
            // history rows; never infer optimization without a persisted
            // valid threshold on the matching Movie grab.
            if (history.Data != null &&
                (history.Data.TryGetValue("optimizationMinimumSavingsPercent", out var savedPercent) ||
                 history.Data.TryGetValue("OptimizationMinimumSavingsPercent", out savedPercent)) &&
                int.TryParse(savedPercent, out var percent) &&
                Optimization.SizeOptimizationPolicy.IsValidPercentage(percent))
            {
                remoteMovie.OptimizationMinimumSavingsPercent = percent;
            }

            return remoteMovie;
        }

        public void Handle(MovieDeletedEvent message)
        {
            var identities = _cache.Values
                .Where(item => item.RemoteMovie?.Movie?.Id == message.Movie.Id)
                .Where(item => !string.IsNullOrWhiteSpace(item.DownloadItem?.DownloadId))
                .Select(item => CacheKey(item.DownloadClient, item.DownloadItem.DownloadId))
                .ToList();

            foreach (var identity in identities)
            {
                _cache.Remove(identity);
            }
        }

        private static TrackedDownloadState GetStateFromHistory(DownloadHistoryEventType eventType)
        {
            return eventType switch
            {
                DownloadHistoryEventType.DownloadImported => TrackedDownloadState.Imported,
                DownloadHistoryEventType.DownloadFailed => TrackedDownloadState.Failed,
                DownloadHistoryEventType.DownloadIgnored => TrackedDownloadState.Ignored,
                _ => TrackedDownloadState.Downloading
            };
        }
    }
}
