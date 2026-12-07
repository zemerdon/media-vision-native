using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Extras;
using MediaVision.Core.History;
using MediaVision.Core.MediaFiles.Commands;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.MediaFiles.EpisodeImport
{
    public interface IImportApprovedEpisodes
    {
        List<ImportResult> Import(List<ImportDecision> decisions, bool newDownload, DownloadClientItem downloadClientItem = null, ImportMode importMode = ImportMode.Auto);
    }

    public class ImportApprovedEpisodes : IImportApprovedEpisodes
    {
        private readonly IUpgradeMediaFiles _episodeFileUpgrader;
        private readonly IQualityDefinitionService _qualityDefinitions;
        private readonly IEpisodeService _episodeService;
        private readonly IMediaFileService _mediaFileService;
        private readonly IExtraService _extraService;
        private readonly IExistingExtraFiles _existingExtraFiles;
        private readonly IDiskProvider _diskProvider;
        private readonly IHistoryService _historyService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly Logger _logger;

        public ImportApprovedEpisodes(IUpgradeMediaFiles episodeFileUpgrader,
                                      IQualityDefinitionService qualityDefinitions,
                                      IEpisodeService episodeService,
                                      IMediaFileService mediaFileService,
                                      IExtraService extraService,
                                      IExistingExtraFiles existingExtraFiles,
                                      IDiskProvider diskProvider,
                                      IHistoryService historyService,
                                      IEventAggregator eventAggregator,
                                      IManageCommandQueue commandQueueManager,
                                      Logger logger)
        {
            _episodeFileUpgrader = episodeFileUpgrader;
            _qualityDefinitions = qualityDefinitions;
            _episodeService = episodeService;
            _mediaFileService = mediaFileService;
            _extraService = extraService;
            _existingExtraFiles = existingExtraFiles;
            _diskProvider = diskProvider;
            _historyService = historyService;
            _eventAggregator = eventAggregator;
            _commandQueueManager = commandQueueManager;
            _logger = logger;
        }

        public List<ImportResult> Import(List<ImportDecision> decisions, bool newDownload, DownloadClientItem downloadClientItem = null, ImportMode importMode = ImportMode.Auto)
        {
            var qualifiedImports = decisions
                .Where(decision => decision.Approved)
                .GroupBy(decision => decision.LocalEpisode.Series.Id)
                .SelectMany(group => group
                    .OrderByDescending(decision => decision.LocalEpisode.Quality, new QualityModelComparer(group.First().LocalEpisode.Series.QualityProfile))
                    .ThenByDescending(decision => decision.LocalEpisode.Size))
                .ToList();

            var importResults = new List<ImportResult>();

            // Reserve an episode only once a candidate may have changed disk or DB.
            // Rejected preflight candidates must not block a later valid candidate.
            var attemptedEpisodeIds = new HashSet<int>();

            foreach (var importDecision in qualifiedImports.OrderBy(e => e.LocalEpisode.Episodes.Select(episode => episode.EpisodeNumber).MinOrDefault())
                                                           .ThenByDescending(e => e.LocalEpisode.Size))
            {
                var localEpisode = importDecision.LocalEpisode;
                var oldFiles = new List<DeletedEpisodeFile>();
                EpisodeFileMoveResult stagedOptimization = null;

                try
                {
                    // Also hold potentially partial writes for rescan/reconciliation.
                    if (localEpisode.Episodes.Any(e => attemptedEpisodeIds.Contains(e.Id)))
                    {
                        importResults.Add(new ImportResult(importDecision, "Episode has already been imported"));
                        continue;
                    }

                    var episodeFile = localEpisode.ToEpisodeFile();
                    episodeFile.Size = _diskProvider.GetFileSize(localEpisode.Path);

                    // Final pre-upgrade gate. Advertised NZB/torrent sizes are
                    // not authoritative. Check the actual source file before
                    // moving/replacing any existing Series media. Manual
                    // Move/Copy is an explicit operator override.
                    if (newDownload && importMode == ImportMode.Auto)
                    {
                        var sizeCheck = SeriesQualitySizePolicy.Check(
                            localEpisode.Series,
                            localEpisode.Episodes,
                            localEpisode.Quality?.Quality,
                            episodeFile.Size,
                            _episodeService,
                            _qualityDefinitions,
                            _logger);

                        if (!sizeCheck.Accepted)
                        {
                            _logger.Warn("Automatic Series import blocked for {0}: {1}", localEpisode.Path, sizeCheck.Message);
                            importResults.Add(new ImportResult(importDecision, sizeCheck.Message));
                            continue;
                        }
                    }

                    if (downloadClientItem?.DownloadId.IsNotNullOrWhiteSpace() == true)
                    {
                        var grabHistory = _historyService.FindByDownloadId(downloadClientItem.DownloadId)
                            .OrderByDescending(h => h.Date)
                            .FirstOrDefault(h => h.EventType == EpisodeHistoryEventType.Grabbed);

                        if (Enum.TryParse(grabHistory?.Data.GetValueOrDefault("indexerFlags"), true, out IndexerFlags flags))
                        {
                            episodeFile.IndexerFlags = flags;
                        }

                        // Prefer the release type from the grabbed history
                        if (Enum.TryParse(grabHistory?.Data.GetValueOrDefault("releaseType"), true, out ReleaseType releaseType) &&
                            releaseType != ReleaseType.Unknown)
                        {
                            episodeFile.ReleaseType = releaseType;
                        }
                    }

                    bool copyOnly;
                    switch (importMode)
                    {
                        default:
                        case ImportMode.Auto:
                            copyOnly = downloadClientItem is { CanMoveFiles: false };
                            break;
                        case ImportMode.Move:
                            copyOnly = false;
                            break;
                        case ImportMode.Copy:
                            copyOnly = true;
                            break;
                    }

                    if (newDownload)
                    {
                        if (downloadClientItem is { OutputPath.IsEmpty: false })
                        {
                            var outputDirectory = downloadClientItem.OutputPath.Directory.ToString();

                            if (outputDirectory.IsParentPath(localEpisode.Path))
                            {
                                episodeFile.OriginalFilePath = outputDirectory.GetRelativePath(localEpisode.Path);
                            }
                        }

                        var hasExistingEpisodeFiles = localEpisode.Episodes.Any(
                            episode => episode.EpisodeFileId > 0);
                        if (importMode == ImportMode.Auto &&
                            hasExistingEpisodeFiles &&
                            localEpisode.Episodes.Count != 1)
                        {
                            // A season/multi-episode replacement can own many
                            // originals. The single-file stage mechanism
                            // cannot safely replace it; never delete first.
                            importResults.Add(new ImportResult(
                                importDecision,
                                "Automatic multi-episode replacement is blocked until every existing file can be staged safely. Use manual review."));
                            continue;
                        }

                        attemptedEpisodeIds.UnionWith(localEpisode.Episodes.Select(e => e.Id));

                        if (importMode == ImportMode.Auto &&
                            hasExistingEpisodeFiles)
                        {
                            localEpisode.ProtectExistingFileUntilImported = true;
                            stagedOptimization = _episodeFileUpgrader.StageOptimizedEpisodeFile(
                                episodeFile, localEpisode, copyOnly);
                            episodeFile = stagedOptimization.EpisodeFile;
                            oldFiles = stagedOptimization.OldFiles;
                        }
                        else
                        {
                            oldFiles = _episodeFileUpgrader.UpgradeEpisodeFile(
                                episodeFile, localEpisode, copyOnly).OldFiles;
                        }
                    }
                    else
                    {
                        attemptedEpisodeIds.UnionWith(localEpisode.Episodes.Select(e => e.Id));

                        // Delete existing files from the DB mapped to this path
                        var previousFiles = _mediaFileService.GetFilesWithRelativePath(localEpisode.Series.Id, episodeFile.RelativePath);

                        foreach (var previousFile in previousFiles)
                        {
                            _mediaFileService.Delete(previousFile, DeleteMediaFileReason.ManualOverride);
                        }
                    }

                    episodeFile = _mediaFileService.Add(episodeFile);

                    if (newDownload)
                    {
                        if (localEpisode.ScriptImported)
                        {
                            _existingExtraFiles.ImportExtraFiles(localEpisode.Series, localEpisode.PossibleExtraFiles, localEpisode.FileNameBeforeRename);

                            if (localEpisode.FileNameBeforeRename != episodeFile.RelativePath)
                            {
                                _extraService.MoveFilesAfterRename(localEpisode.Series, episodeFile);
                            }
                        }

                        if (!localEpisode.ScriptImported || localEpisode.ShouldImportExtras)
                        {
                            _extraService.ImportEpisode(localEpisode, episodeFile, copyOnly);
                        }
                    }

                    if (stagedOptimization != null)
                    {
                        // Unlike legacy upgrade flow, the new file is already
                        // transferred, present and registered before we recycle
                        // its predecessor. A failed earlier step leaves the
                        // old physical media and DB record untouched.
                        _episodeFileUpgrader.CompleteOptimizedEpisodeFileReplacement(
                            episodeFile, localEpisode, stagedOptimization);
                    }

                    _eventAggregator.PublishEvent(new EpisodeImportedEvent(localEpisode, episodeFile, oldFiles, newDownload, downloadClientItem));
                    importResults.Add(new ImportResult(importDecision, episodeFile));
                }
                catch (RootFolderNotFoundException e)
                {
                    _logger.Warn(e, "Couldn't import episode " + localEpisode);
                    _eventAggregator.PublishEvent(new EpisodeImportFailedEvent(e, localEpisode, newDownload, downloadClientItem));

                    importResults.Add(new ImportResult(importDecision, "Failed to import episode, Root folder missing."));
                }
                catch (DestinationAlreadyExistsException e)
                {
                    _logger.Warn(e, "Couldn't import episode " + localEpisode);
                    importResults.Add(new ImportResult(importDecision, "Failed to import episode, Destination already exists."));

                    _commandQueueManager.Push(new RescanSeriesCommand(localEpisode.Series.Id));
                }
                catch (RecycleBinException e)
                {
                    _logger.Warn(e, "Couldn't import episode " + localEpisode);
                    _eventAggregator.PublishEvent(new EpisodeImportFailedEvent(e, localEpisode, newDownload, downloadClientItem));

                    importResults.Add(new ImportResult(importDecision, "Failed to import episode, unable to move existing file to the Recycle Bin."));
                }
                catch (Exception e)
                {
                    _logger.Warn(e, "Couldn't import episode " + localEpisode);
                    importResults.Add(new ImportResult(importDecision, "Failed to import episode"));
                }
            }

            // Adding all the rejected decisions
            importResults.AddRange(decisions.Where(c => !c.Approved)
                                            .Select(d => new ImportResult(d, d.Rejections.Select(r => r.Message).ToArray())));

            return importResults;
        }
    }
}
