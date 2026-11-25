using System;
using System.IO;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.History;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Tv.Events;

namespace MediaVision.Core.Download.History
{
    public interface IDownloadHistoryService
    {
        bool DownloadAlreadyImported(string downloadId);
        DownloadHistory GetLatestDownloadHistoryItem(string downloadId);
        DownloadHistory GetLatestMovieDownloadHistoryItem(string downloadId, int downloadClientId);
        DownloadHistory GetLatestGrab(string downloadId);
    }

    public class DownloadHistoryService : IDownloadHistoryService,
                                          IHandle<EpisodeGrabbedEvent>,
                                          IHandle<MovieGrabbedEvent>,
                                          IHandle<MovieDownloadCompletedEvent>,
                                          IHandle<EpisodeImportedEvent>,
                                          IHandle<DownloadCompletedEvent>,
                                          IHandle<DownloadFailedEvent>,
                                          IHandle<MovieDownloadFailedEvent>,
                                          IHandle<DownloadIgnoredEvent>,
                                          IHandle<SeriesDeletedEvent>
    {
        private readonly IDownloadHistoryRepository _repository;
        private readonly IHistoryService _historyService;

        public DownloadHistoryService(IDownloadHistoryRepository repository, IHistoryService historyService)
        {
            _repository = repository;
            _historyService = historyService;
        }

        public bool DownloadAlreadyImported(string downloadId)
        {
            var events = _repository.FindBySeriesDownloadId(downloadId);

            // Events are ordered by date descending, if a grabbed event comes before an imported event then it was never imported
            // or grabbed again after importing and should be reprocessed.
            foreach (var e in events)
            {
                if (e.EventType == DownloadHistoryEventType.DownloadGrabbed)
                {
                    return false;
                }

                if (e.EventType == DownloadHistoryEventType.DownloadImported)
                {
                    return true;
                }
            }

            return false;
        }

        public DownloadHistory GetLatestDownloadHistoryItem(string downloadId)
        {
            var events = _repository.FindBySeriesDownloadId(downloadId);

            // Events are ordered by date descending. We'll return the most recent expected event.
            foreach (var e in events)
            {
                if (e.EventType == DownloadHistoryEventType.DownloadIgnored)
                {
                    return e;
                }

                if (e.EventType == DownloadHistoryEventType.DownloadGrabbed)
                {
                    return e;
                }

                if (e.EventType == DownloadHistoryEventType.DownloadImported)
                {
                    return e;
                }

                if (e.EventType == DownloadHistoryEventType.DownloadFailed)
                {
                    return e;
                }
            }

            return null;
        }

        public DownloadHistory GetLatestMovieDownloadHistoryItem(string downloadId, int downloadClientId)
        {
            return _repository.FindByMovieDownloadId(downloadId, downloadClientId)
                .FirstOrDefault(item =>
                    item.EventType == DownloadHistoryEventType.DownloadIgnored ||
                    item.EventType == DownloadHistoryEventType.DownloadGrabbed ||
                    item.EventType == DownloadHistoryEventType.DownloadImported ||
                    item.EventType == DownloadHistoryEventType.DownloadFailed);
        }

        public DownloadHistory GetLatestGrab(string downloadId)
        {
            return _repository.FindBySeriesDownloadId(downloadId)
                              .FirstOrDefault(d => d.EventType == DownloadHistoryEventType.DownloadGrabbed);
        }

        public void Handle(EpisodeGrabbedEvent message)
        {
            // Don't store grabbed events for clients that don't download IDs
            if (message.DownloadId.IsNullOrWhiteSpace())
            {
                return;
            }

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadGrabbed,
                SeriesId = message.Episode.Series.Id,
                DownloadId = message.DownloadId,
                SourceTitle = message.Episode.Release.Title,
                Date = DateTime.UtcNow,
                Protocol = message.Episode.Release.DownloadProtocol,
                IndexerId = message.Episode.Release.IndexerId,
                DownloadClientId = message.DownloadClientId,
                Release =  message.Episode.Release
            };

            history.Data.Add("Indexer", message.Episode.Release.Indexer);
            history.Data.Add("DownloadClient", message.DownloadClient);
            history.Data.Add("DownloadClientName", message.DownloadClientName);
            history.Data.Add("CustomFormatScore", message.Episode.CustomFormatScore.ToString());
            if (message.Episode.OptimizationMinimumSavingsPercent is int percent &&
                Optimization.SizeOptimizationPolicy.IsValidPercentage(percent))
            {
                history.Data.Add("OptimizationMinimumSavingsPercent", percent.ToString());
            }

            _repository.Insert(history);
        }

        public void Handle(MovieGrabbedEvent message)
        {
            if (message.DownloadId.IsNullOrWhiteSpace())
            {
                return;
            }

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadGrabbed,
                SeriesId = 0,
                MovieId = message.Movie.Movie.Id,
                DownloadId = message.DownloadId,
                SourceTitle = message.Movie.Release.Title,
                Date = DateTime.UtcNow,
                Protocol = message.Movie.Release.DownloadProtocol,
                IndexerId = message.Movie.Release.IndexerId,
                DownloadClientId = message.DownloadClientId,
                Release = message.Movie.Release
            };

            history.Data.Add("Indexer", message.Movie.Release.Indexer);
            history.Data.Add("DownloadClient", message.DownloadClient);
            history.Data.Add("DownloadClientName", message.DownloadClientName);
            history.Data.Add("ReleaseSource", message.Movie.ReleaseSource.ToString());
            history.Data.Add("Size", message.Movie.Release.Size.ToString());
            history.Data.Add("CustomFormatScore", message.Movie.CustomFormatScore.ToString());
            if (message.Movie.OptimizationMinimumSavingsPercent is int percent &&
                Optimization.SizeOptimizationPolicy.IsValidPercentage(percent))
            {
                history.Data.Add("OptimizationMinimumSavingsPercent", percent.ToString());
            }

            _repository.Insert(history);
        }

        public void Handle(MovieDownloadCompletedEvent message)
        {
            var downloadItem = message.TrackedDownload.DownloadItem;

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadImported,
                SeriesId = 0,
                MovieId = message.MovieId,
                DownloadId = downloadItem.DownloadId,
                SourceTitle = downloadItem.Title,
                Date = DateTime.UtcNow,
                Protocol = message.TrackedDownload.Protocol,
                DownloadClientId = message.TrackedDownload.DownloadClient
            };

            history.Data.Add("DownloadClient", downloadItem.DownloadClientInfo.Type);
            history.Data.Add("DownloadClientName", downloadItem.DownloadClientInfo.Name);
            history.Data.Add("DestinationPath", message.MovieFile.Path);
            history.Data.Add("Size", message.MovieFile.Size.ToString());
            history.Data.Add("IsUpgrade", message.IsUpgrade.ToString());
            if (message.TrackedDownload?.RemoteMovie?.OptimizationMinimumSavingsPercent is int &&
                message.IsUpgrade &&
                message.PreviousSize is > 0 &&
                message.MovieFile?.Size > 0)
            {
                if (!string.IsNullOrWhiteSpace(message.PreviousPath))
                {
                    history.Data.Add("OptimizationOriginalPath", message.PreviousPath);
                }

                history.Data.Add("OptimizationOriginalSize", message.PreviousSize.Value.ToString());
                history.Data.Add("OptimizationImportedSize", message.MovieFile.Size.ToString());
                history.Data.Add(
                    "OptimizationSavedBytes",
                    (message.PreviousSize.Value - message.MovieFile.Size).ToString());
            }

            _repository.Insert(history);
        }

        public void Handle(EpisodeImportedEvent message)
        {
            if (!message.NewDownload)
            {
                return;
            }

            var downloadId = message.DownloadId;

            // Try to find the downloadId if the user used manual import (from wanted: missing) or the
            // API to import and downloadId wasn't provided.

            if (downloadId.IsNullOrWhiteSpace())
            {
                downloadId = _historyService.FindDownloadId(message);
            }

            if (downloadId.IsNullOrWhiteSpace())
            {
                return;
            }

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.FileImported,
                SeriesId = message.ImportedEpisode.SeriesId,
                DownloadId = downloadId,
                SourceTitle = message.EpisodeInfo.Path,
                Date = DateTime.UtcNow,
                Protocol = message.DownloadClientInfo.Protocol,
                DownloadClientId = message.DownloadClientInfo.Id
            };

            history.Data.Add("DownloadClient", message.DownloadClientInfo.Type);
            history.Data.Add("DownloadClientName", message.DownloadClientInfo.Name);
            history.Data.Add("SourcePath", message.EpisodeInfo.Path);
            history.Data.Add("DestinationPath", Path.Combine(message.EpisodeInfo.Series.Path, message.ImportedEpisode.RelativePath));
            if (message.EpisodeInfo.OptimizationMinimumSavingsPercent is int &&
                message.OldFiles?.Count == 1 &&
                message.OldFiles[0].EpisodeFile?.Size > 0 &&
                message.ImportedEpisode.Size > 0)
            {
                var original = message.OldFiles[0].EpisodeFile;
                history.Data.Add("OptimizationOriginalSize", original.Size.ToString());
                history.Data.Add("OptimizationImportedSize", message.ImportedEpisode.Size.ToString());
                history.Data.Add("OptimizationSavedBytes", (original.Size - message.ImportedEpisode.Size).ToString());
                history.Data.Add("OptimizationOriginalPath", Path.Combine(message.EpisodeInfo.Series.Path, original.RelativePath));
            }

            _repository.Insert(history);
        }

        public void Handle(DownloadCompletedEvent message)
        {
            var downloadItem = message.TrackedDownload.DownloadItem;

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadImported,
                SeriesId = message.SeriesId,
                DownloadId = downloadItem.DownloadId,
                SourceTitle = downloadItem.Title,
                Date = DateTime.UtcNow,
                Protocol = message.TrackedDownload.Protocol,
                DownloadClientId = message.TrackedDownload.DownloadClient
            };

            history.Data.Add("DownloadClient", downloadItem.DownloadClientInfo.Type);
            history.Data.Add("DownloadClientName", downloadItem.DownloadClientInfo.Name);

            _repository.Insert(history);
        }

        public void Handle(DownloadFailedEvent message)
        {
            // Don't track failed download for an unknown download
            if (message.TrackedDownload == null)
            {
                return;
            }

            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadFailed,
                SeriesId = message.SeriesId,
                DownloadId = message.DownloadId,
                SourceTitle = message.SourceTitle,
                Date = DateTime.UtcNow,
                Protocol = message.TrackedDownload.Protocol,
                DownloadClientId = message.TrackedDownload.DownloadClient
            };

            history.Data.Add("DownloadClient", message.TrackedDownload.DownloadItem.DownloadClientInfo.Type);
            history.Data.Add("DownloadClientName", message.TrackedDownload.DownloadItem.DownloadClientInfo.Name);

            _repository.Insert(history);
        }

        public void Handle(MovieDownloadFailedEvent message)
        {
            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadFailed,
                SeriesId = 0,
                MovieId = message.MovieId,
                DownloadId = message.DownloadId,
                SourceTitle = message.SourceTitle,
                Date = DateTime.UtcNow,
                Protocol = message.Protocol,
                DownloadClientId = message.DownloadClientId
            };

            if (message.TrackedDownload != null)
            {
                history.Data.Add("DownloadClient", message.TrackedDownload.DownloadItem.DownloadClientInfo.Type);
                history.Data.Add("DownloadClientName", message.TrackedDownload.DownloadItem.DownloadClientInfo.Name);
            }
            else
            {
                history.Data.Add("DownloadClient", message.DownloadClient ?? string.Empty);
                history.Data.Add("DownloadClientName", message.Data != null && message.Data.TryGetValue("DownloadClientName", out var downloadClientName) ? downloadClientName : string.Empty);
            }

            history.Data.Add("Message", message.Message ?? string.Empty);
            history.Data.Add("Source", message.Source ?? string.Empty);

            _repository.Insert(history);
        }

        public void Handle(DownloadIgnoredEvent message)
        {
            var history = new DownloadHistory
            {
                EventType = DownloadHistoryEventType.DownloadIgnored,
                SeriesId = message.SeriesId,
                DownloadId = message.DownloadId,
                SourceTitle = message.SourceTitle,
                Date = DateTime.UtcNow,
                Protocol = message.DownloadClientInfo.Protocol,
                DownloadClientId = message.DownloadClientInfo.Id
            };

            history.Data.Add("DownloadClient", message.DownloadClientInfo.Type);
            history.Data.Add("DownloadClientName", message.DownloadClientInfo.Name);

            _repository.Insert(history);
        }

        public void Handle(SeriesDeletedEvent message)
        {
            _repository.DeleteBySeriesIds(message.Series.Select(m => m.Id).ToList());
        }
    }
}
