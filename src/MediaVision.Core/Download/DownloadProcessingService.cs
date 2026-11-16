using System;
using System.Linq;
using MediaVision.Core.Configuration;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.DownloadClients;
using NLog;

namespace MediaVision.Core.Download
{
    public class DownloadProcessingService : IExecute<ProcessMonitoredDownloadsCommand>
    {
        private readonly IConfigService _configService;
        private readonly IMovieDownloadConfigService _movieDownloadConfigService;
        private readonly ICompletedDownloadService _completedDownloadService;
        private readonly IMovieCompletedDownloadService _movieCompletedDownloadService;
        private readonly IFailedDownloadService _failedDownloadService;
        private readonly IMovieFailedDownloadService _movieFailedDownloadService;
        private readonly ITrackedDownloadService _trackedDownloadService;
        private readonly IMovieTrackedDownloadService _movieTrackedDownloadService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public DownloadProcessingService(IConfigService configService,
                                         IMovieDownloadConfigService movieDownloadConfigService,
                                         ICompletedDownloadService completedDownloadService,
                                         IMovieCompletedDownloadService movieCompletedDownloadService,
                                         IFailedDownloadService failedDownloadService,
                                         IMovieFailedDownloadService movieFailedDownloadService,
                                         ITrackedDownloadService trackedDownloadService,
                                         IMovieTrackedDownloadService movieTrackedDownloadService,
                                         IEventAggregator eventAggregator,
                                         Logger logger)
        {
            _configService = configService;
            _movieDownloadConfigService = movieDownloadConfigService;
            _completedDownloadService = completedDownloadService;
            _movieCompletedDownloadService = movieCompletedDownloadService;
            _failedDownloadService = failedDownloadService;
            _movieFailedDownloadService = movieFailedDownloadService;
            _trackedDownloadService = trackedDownloadService;
            _movieTrackedDownloadService = movieTrackedDownloadService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        private void RemoveCompletedDownloads()
        {
            var trackedDownloads = _trackedDownloadService.GetTrackedDownloads()
                                                          .Where(t => t.DownloadItem.CanBeRemoved && t.State == TrackedDownloadState.Imported)
                                                          .ToList();

            foreach (var trackedDownload in trackedDownloads)
            {
                _eventAggregator.PublishEvent(new DownloadCanBeRemovedEvent(trackedDownload));
            }
        }

        private void RemoveCompletedMovieDownloads()
        {
            var trackedDownloads = _movieTrackedDownloadService.GetTrackedDownloads()
                .Where(download => download.DownloadItem.CanBeRemoved && download.State == TrackedDownloadState.Imported)
                .ToList();

            foreach (var trackedDownload in trackedDownloads)
            {
                _eventAggregator.PublishEvent(new MovieDownloadCanBeRemovedEvent(trackedDownload));
            }
        }

        public void Execute(ProcessMonitoredDownloadsCommand message)
        {
            var enableCompletedDownloadHandling = _configService.EnableCompletedDownloadHandling;
            var enableMovieCompletedDownloadHandling = _movieDownloadConfigService.GetConfig().EnableCompletedDownloadHandling;

            var trackedDownloads = _trackedDownloadService.GetTrackedDownloads()
                                                          .Where(t => t.IsTrackable)
                                                          .ToList();

            foreach (var trackedDownload in trackedDownloads)
            {
                try
                {
                    // Process completed items followed by failed, this allows failed imports to have
                    // their state changed and be processed immediately instead of the next execution.

                    if (enableCompletedDownloadHandling && trackedDownload.State == TrackedDownloadState.ImportPending)
                    {
                        _completedDownloadService.Import(trackedDownload);
                    }

                    if (trackedDownload.State == TrackedDownloadState.FailedPending)
                    {
                        _failedDownloadService.ProcessFailed(trackedDownload);
                    }
                }
                catch (Exception e)
                {
                    _logger.Debug(e, "Failed to process download: {0}", trackedDownload.DownloadItem.Title);
                }
            }

            var movieTrackedDownloads = _movieTrackedDownloadService.GetTrackedDownloads()
                .Where(t => t.IsTrackable)
                .ToList();

            foreach (var trackedDownload in movieTrackedDownloads)
            {
                try
                {
                    if (enableMovieCompletedDownloadHandling && trackedDownload.State == TrackedDownloadState.ImportPending)
                    {
                        _movieCompletedDownloadService.Import(trackedDownload);
                    }

                    if (trackedDownload.State == TrackedDownloadState.FailedPending)
                    {
                        _movieFailedDownloadService.ProcessFailed(trackedDownload);
                    }
                }
                catch (Exception e)
                {
                    _logger.Debug(e, "Failed to process Movie download: {0}", trackedDownload.DownloadItem.Title);
                }
            }

            // Imported downloads are no longer trackable so process them after processing trackable downloads.
            RemoveCompletedDownloads();
            RemoveCompletedMovieDownloads();

            _eventAggregator.PublishEvent(new DownloadsProcessedEvent());
        }
    }
}
