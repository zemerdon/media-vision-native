using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Common.Extensions;
using MediaVision.Common.TPL;
using MediaVision.Core.Configuration;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.DownloadClients;
using NLog;

namespace MediaVision.Core.Download.TrackedDownloads
{
    public class DownloadMonitoringService : IExecute<RefreshMonitoredDownloadsCommand>,
                                             IExecute<CheckForFinishedDownloadCommand>,
                                             IHandle<EpisodeGrabbedEvent>,
                                             IHandle<MovieGrabbedEvent>,
                                             IHandle<EpisodeImportedEvent>,
                                             IHandle<ManualInteractionRequiredEvent>,
                                             IHandle<DownloadsProcessedEvent>,
                                             IHandle<TrackedDownloadsRemovedEvent>
    {
        private readonly IDownloadClientStatusService _downloadClientStatusService;
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IMovieDownloadClientStatusService _movieDownloadClientStatusService;
        private readonly IMovieDownloadClientFactory _movieDownloadClientFactory;
        private readonly IMovieDownloadConfigService _movieDownloadConfigService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IManageCommandQueue _manageCommandQueue;
        private readonly IConfigService _configService;
        private readonly IFailedDownloadService _failedDownloadService;
        private readonly IMovieFailedDownloadService _movieFailedDownloadService;
        private readonly ICompletedDownloadService _completedDownloadService;
        private readonly IMovieCompletedDownloadService _movieCompletedDownloadService;
        private readonly ITrackedDownloadService _trackedDownloadService;
        private readonly IMovieTrackedDownloadService _movieTrackedDownloadService;
        private readonly Logger _logger;
        private readonly Debouncer _refreshDebounce;
        private readonly ICached<bool> _seriesPostImportCategoryRetry;
        private readonly ICached<bool> _moviePostImportCategoryRetry;

        public DownloadMonitoringService(IDownloadClientStatusService downloadClientStatusService,
                                         IDownloadClientFactory downloadClientFactory,
                                         IMovieDownloadClientStatusService movieDownloadClientStatusService,
                                         IMovieDownloadClientFactory movieDownloadClientFactory,
                                         IMovieDownloadConfigService movieDownloadConfigService,
                                         IEventAggregator eventAggregator,
                                         IManageCommandQueue manageCommandQueue,
                                         IConfigService configService,
                                         ICacheManager cacheManager,
                                         IFailedDownloadService failedDownloadService,
                                         IMovieFailedDownloadService movieFailedDownloadService,
                                         ICompletedDownloadService completedDownloadService,
                                         IMovieCompletedDownloadService movieCompletedDownloadService,
                                         ITrackedDownloadService trackedDownloadService,
                                         IMovieTrackedDownloadService movieTrackedDownloadService,
                                         Logger logger)
        {
            _downloadClientStatusService = downloadClientStatusService;
            _downloadClientFactory = downloadClientFactory;
            _movieDownloadClientStatusService = movieDownloadClientStatusService;
            _movieDownloadClientFactory = movieDownloadClientFactory;
            _movieDownloadConfigService = movieDownloadConfigService;
            _eventAggregator = eventAggregator;
            _manageCommandQueue = manageCommandQueue;
            _configService = configService;
            _failedDownloadService = failedDownloadService;
            _movieFailedDownloadService = movieFailedDownloadService;
            _completedDownloadService = completedDownloadService;
            _movieCompletedDownloadService = movieCompletedDownloadService;
            _trackedDownloadService = trackedDownloadService;
            _movieTrackedDownloadService = movieTrackedDownloadService;
            _logger = logger;

            _refreshDebounce = new Debouncer(QueueRefresh, TimeSpan.FromSeconds(5));
            _seriesPostImportCategoryRetry = cacheManager.GetCache<bool>(GetType(), "seriesPostImportCategoryRetry");
            _moviePostImportCategoryRetry = cacheManager.GetCache<bool>(GetType(), "moviePostImportCategoryRetry");
        }

        private void QueueRefresh()
        {
            _manageCommandQueue.Push(new RefreshMonitoredDownloadsCommand(), CommandPriority.High);
        }

        private void Refresh()
        {
            _refreshDebounce.Pause();
            try
            {
                _seriesPostImportCategoryRetry.ClearExpired();
                _moviePostImportCategoryRetry.ClearExpired();

                var seriesDownloadClients = _downloadClientFactory.DownloadHandlingEnabled();
                var movieDownloadClients = _movieDownloadClientFactory.DownloadHandlingEnabled();

                var trackedDownloads = new List<TrackedDownload>();
                var movieTrackedDownloads = new List<MovieTrackedDownload>();

                foreach (var downloadClient in seriesDownloadClients)
                {
                    var clientTrackedDownloads = ProcessClientDownloads(downloadClient);
                    trackedDownloads.AddRange(clientTrackedDownloads.Where(DownloadIsTrackable));
                }

                foreach (var downloadClient in movieDownloadClients)
                {
                    movieTrackedDownloads.AddRange(
                        ProcessMovieClientDownloads(downloadClient)
                            .Where(MovieDownloadIsTrackable));
                }

                _trackedDownloadService.UpdateTrackable(trackedDownloads);
                _movieTrackedDownloadService.UpdateTrackable(movieTrackedDownloads);
                _eventAggregator.PublishEvent(new TrackedDownloadRefreshedEvent(trackedDownloads));
                _eventAggregator.PublishEvent(new MovieTrackedDownloadRefreshedEvent(movieTrackedDownloads));
                _manageCommandQueue.Push(new ProcessMonitoredDownloadsCommand(), CommandPriority.High);
            }
            finally
            {
                _refreshDebounce.Resume();
            }
        }

        private List<TrackedDownload> ProcessClientDownloads(IDownloadClient downloadClient)
        {
            var downloadClientItems = new List<DownloadClientItem>();
            var trackedDownloads = new List<TrackedDownload>();

            try
            {
                downloadClientItems = downloadClient.GetItems().ToList();

                _downloadClientStatusService.RecordSuccess(downloadClient.Definition.Id);
            }
            catch (Exception ex)
            {
                // TODO: Stop tracking items for the offline client

                _downloadClientStatusService.RecordFailure(downloadClient.Definition.Id);
                _logger.Warn(ex, "Unable to retrieve queue and history items from " + downloadClient.Definition.Name);
            }

            foreach (var downloadItem in downloadClientItems)
            {
                var item = ProcessClientItem(downloadClient, downloadItem);
                trackedDownloads.AddIfNotNull(item);
            }

            return trackedDownloads;
        }

        private List<MovieTrackedDownload> ProcessMovieClientDownloads(IMovieDownloadClient downloadClient)
        {
            var trackedDownloads = new List<MovieTrackedDownload>();

            try
            {
                foreach (var downloadItem in downloadClient.GetMovieItems())
                {
                    var trackedDownload = _movieTrackedDownloadService.TrackDownload(
                        (MovieDownloadClientDefinition)downloadClient.Definition,
                        downloadItem);

                    RetryMoviePostImportCategory(downloadClient, trackedDownload);

                    if (trackedDownload is { State: TrackedDownloadState.Downloading or TrackedDownloadState.ImportBlocked })
                    {
                        _movieFailedDownloadService.Check(trackedDownload);
                        _movieCompletedDownloadService.Check(trackedDownload);
                    }

                    trackedDownloads.Add(trackedDownload);
                }

                _movieDownloadClientStatusService.RecordSuccess(downloadClient.Definition.Id);
            }
            catch (Exception ex)
            {
                _movieDownloadClientStatusService.RecordFailure(downloadClient.Definition.Id);
                _logger.Warn(ex, "Unable to retrieve Movie queue and history items from " + downloadClient.Definition.Name);
            }

            return trackedDownloads;
        }

        private TrackedDownload ProcessClientItem(IDownloadClient downloadClient, DownloadClientItem downloadItem)
        {
            TrackedDownload trackedDownload = null;

            try
            {
                trackedDownload =
                    _trackedDownloadService.TrackDownload((DownloadClientDefinition)downloadClient.Definition,
                        downloadItem);

                RetrySeriesPostImportCategory(downloadClient, trackedDownload);

                if (trackedDownload is { State: TrackedDownloadState.Downloading or TrackedDownloadState.ImportBlocked })
                {
                    _failedDownloadService.Check(trackedDownload);
                    _completedDownloadService.Check(trackedDownload);
                }
            }
            catch (Exception e)
            {
                _logger.Error(e, "Couldn't process tracked download {0}", downloadItem.Title);
            }

            return trackedDownload;
        }

        private void RetrySeriesPostImportCategory(IDownloadClient downloadClient, TrackedDownload trackedDownload)
        {
            if (trackedDownload?.State != TrackedDownloadState.Imported ||
                downloadClient is not IPostImportCategoryReconciler reconciler ||
                !reconciler.NeedsPostImportCategoryUpdate(trackedDownload.DownloadItem))
            {
                return;
            }

            var item = trackedDownload.DownloadItem;
            var retryKey = string.Format("{0}:{1}:{2}",
                downloadClient.Definition.Id,
                item.DownloadId.ToUpperInvariant(),
                item.Category.ToLowerInvariant());

            if (_seriesPostImportCategoryRetry.Find(retryKey))
            {
                return;
            }

            _seriesPostImportCategoryRetry.Set(retryKey, true, TimeSpan.FromSeconds(30));

            try
            {
                downloadClient.MarkItemAsImported(item);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Could not reconcile the Series post-import category for {0}", item.Title);
            }
        }

        private void RetryMoviePostImportCategory(IMovieDownloadClient downloadClient, MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload?.State != TrackedDownloadState.Imported ||
                downloadClient is not IPostImportCategoryReconciler reconciler ||
                !reconciler.NeedsPostImportCategoryUpdate(trackedDownload.DownloadItem))
            {
                return;
            }

            var item = trackedDownload.DownloadItem;
            var retryKey = string.Format("{0}:{1}:{2}",
                downloadClient.Definition.Id,
                item.DownloadId.ToUpperInvariant(),
                item.Category.ToLowerInvariant());

            if (_moviePostImportCategoryRetry.Find(retryKey))
            {
                return;
            }

            _moviePostImportCategoryRetry.Set(retryKey, true, TimeSpan.FromSeconds(30));

            try
            {
                downloadClient.MarkMovieItemAsImported(item);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Could not reconcile the Movie post-import category for {0}", item.Title);
            }
        }

        private bool DownloadIsTrackable(TrackedDownload trackedDownload)
        {
            // If the download has already been imported, failed or the user ignored it don't track it
            if (trackedDownload.State == TrackedDownloadState.Imported ||
                trackedDownload.State == TrackedDownloadState.Failed ||
                trackedDownload.State == TrackedDownloadState.Ignored)
            {
                return false;
            }

            // If CDH is disabled and the download status is complete don't track it
            if (!_configService.EnableCompletedDownloadHandling && trackedDownload.DownloadItem.Status == DownloadItemStatus.Completed)
            {
                return false;
            }

            return true;
        }

        private bool MovieDownloadIsTrackable(MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload.State == TrackedDownloadState.Imported ||
                trackedDownload.State == TrackedDownloadState.Failed ||
                trackedDownload.State == TrackedDownloadState.Ignored)
            {
                return false;
            }

            if (!_movieDownloadConfigService.GetConfig().EnableCompletedDownloadHandling &&
                trackedDownload.DownloadItem.Status == DownloadItemStatus.Completed)
            {
                return false;
            }

            return true;
        }

        public void Execute(RefreshMonitoredDownloadsCommand message)
        {
            Refresh();
        }

        public void Execute(CheckForFinishedDownloadCommand message)
        {
            _logger.Warn("A third party app used the deprecated CheckForFinishedDownload command, it should be updated RefreshMonitoredDownloads instead");
            Refresh();
        }

        public void Handle(EpisodeGrabbedEvent message)
        {
            _refreshDebounce.Execute();
        }

        public void Handle(MovieGrabbedEvent message)
        {
            _refreshDebounce.Execute();
        }

        public void Handle(ManualInteractionRequiredEvent message)
        {
            _refreshDebounce.Execute();
        }

        public void Handle(EpisodeImportedEvent message)
        {
            _refreshDebounce.Execute();
        }

        public void Handle(DownloadsProcessedEvent message)
        {
            var trackedDownloads = _trackedDownloadService.GetTrackedDownloads().Where(t => t.IsTrackable && DownloadIsTrackable(t)).ToList();

            _eventAggregator.PublishEvent(new TrackedDownloadRefreshedEvent(trackedDownloads));

            var movieTrackedDownloads = _movieTrackedDownloadService.GetTrackedDownloads()
                .Where(t => t.IsTrackable && MovieDownloadIsTrackable(t))
                .ToList();
            _eventAggregator.PublishEvent(new MovieTrackedDownloadRefreshedEvent(movieTrackedDownloads));
        }

        public void Handle(TrackedDownloadsRemovedEvent message)
        {
            var trackedDownloads = _trackedDownloadService.GetTrackedDownloads().Where(t => t.IsTrackable && DownloadIsTrackable(t)).ToList();

            _eventAggregator.PublishEvent(new TrackedDownloadRefreshedEvent(trackedDownloads));

            var movieTrackedDownloads = _movieTrackedDownloadService.GetTrackedDownloads()
                .Where(t => t.IsTrackable && MovieDownloadIsTrackable(t))
                .ToList();
            _eventAggregator.PublishEvent(new MovieTrackedDownloadRefreshedEvent(movieTrackedDownloads));
        }
    }
}
