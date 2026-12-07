using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Extras;
using MediaVision.Core.MediaFiles.EpisodeImport;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.MediaFiles
{
    public interface IUpgradeMediaFiles
    {
        EpisodeFileMoveResult UpgradeEpisodeFile(EpisodeFile episodeFile, LocalEpisode localEpisode, bool copyOnly = false);
        EpisodeFileMoveResult StageOptimizedEpisodeFile(EpisodeFile episodeFile, LocalEpisode localEpisode, bool copyOnly = false);
        void CompleteOptimizedEpisodeFileReplacement(EpisodeFile newFile, LocalEpisode localEpisode, EpisodeFileMoveResult staged);
    }

    public class UpgradeMediaFileService : IUpgradeMediaFiles
    {
        private readonly IRecycleBinProvider _recycleBinProvider;
        private readonly IMediaFileService _mediaFileService;
        private readonly IMoveEpisodeFiles _episodeFileMover;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;
        private readonly IExtraService _extraService;
        private readonly IEventAggregator _eventAggregator;

        public UpgradeMediaFileService(IRecycleBinProvider recycleBinProvider,
                                       IMediaFileService mediaFileService,
                                       IMoveEpisodeFiles episodeFileMover,
                                       IDiskProvider diskProvider,
                                       Logger logger,
                                       IExtraService extraService,
                                       IEventAggregator eventAggregator)
        {
            _recycleBinProvider = recycleBinProvider;
            _mediaFileService = mediaFileService;
            _episodeFileMover = episodeFileMover;
            _diskProvider = diskProvider;
            _logger = logger;
            _extraService = extraService;
            _eventAggregator = eventAggregator;
        }

        public EpisodeFileMoveResult StageOptimizedEpisodeFile(
            EpisodeFile episodeFile,
            LocalEpisode localEpisode,
            bool copyOnly = false)
        {
            // The original remains untouched through staging and registration.
            // A dedicated unique filename prevents the mover from overwriting
            // an existing source path during an Optimize-only replacement.
            if ((!localEpisode.ProtectExistingFileUntilImported &&
                 localEpisode.OptimizationMinimumSavingsPercent is not int) ||
                localEpisode.Episodes?.Count != 1 ||
                localEpisode.Episodes[0].EpisodeFileId <= 0 ||
                localEpisode.Episodes[0].EpisodeFile?.Value == null)
            {
                throw new System.InvalidOperationException(
                    "Unsafe Optimize replacement: expected exactly one previously imported episode");
            }

            var oldFile = localEpisode.Episodes[0].EpisodeFile.Value;
            if (oldFile.Episodes?.Value?.Count != 1 ||
                oldFile.Id != localEpisode.Episodes[0].EpisodeFileId)
            {
                throw new System.InvalidOperationException(
                    "Unsafe Optimize replacement: existing file has shared or mismatched episode coverage");
            }

            var rootFolder = _diskProvider.GetParentFolder(localEpisode.Series.Path);
            if (!_diskProvider.FolderExists(rootFolder))
            {
                throw new RootFolderNotFoundException($"Root folder '{rootFolder}' was not found.");
            }

            var oldPath = Path.Combine(localEpisode.Series.Path, oldFile.RelativePath);
            if (Path.GetFullPath(localEpisode.Path) == Path.GetFullPath(oldPath))
            {
                throw new System.InvalidOperationException(
                    "Optimize source is the original episode file; refusing to move or overwrite it");
            }

            if (!_diskProvider.FileExists(oldPath))
            {
                throw new FileNotFoundException("Original episode file not found", oldPath);
            }

            var result = new EpisodeFileMoveResult();
            result.OldFiles.Add(new DeletedEpisodeFile(oldFile, null));
            result.EpisodeFile = copyOnly
                ? _episodeFileMover.CopyEpisodeFile(episodeFile, localEpisode)
                : _episodeFileMover.MoveEpisodeFile(episodeFile, localEpisode);

            // The physical transfer must complete and be readable before an
            // import is registered or a prior file may even be considered.
            var newPath = Path.Combine(localEpisode.Series.Path, result.EpisodeFile.RelativePath);
            if (newPath == oldPath ||
                !_diskProvider.FileExists(newPath) ||
                _diskProvider.GetFileSize(newPath) <= 0 ||
                _diskProvider.GetFileSize(newPath) != episodeFile.Size)
            {
                throw new System.IO.IOException(
                    "Optimized episode file was not transferred to a separate destination");
            }

            localEpisode.OldFiles = result.OldFiles;
            return result;
        }

        public void CompleteOptimizedEpisodeFileReplacement(
            EpisodeFile newFile,
            LocalEpisode localEpisode,
            EpisodeFileMoveResult staged)
        {
            if (newFile?.Id <= 0 || staged?.OldFiles?.Count != 1 ||
                (!localEpisode.ProtectExistingFileUntilImported &&
                 localEpisode.OptimizationMinimumSavingsPercent is not int))
            {
                throw new System.InvalidOperationException(
                    "Protected episode replacement is not registered for safe cleanup");
            }

            var newPath = Path.Combine(localEpisode.Series.Path, newFile.RelativePath);
            if (!_diskProvider.FileExists(newPath) ||
                _diskProvider.GetFileSize(newPath) <= 0 ||
                _diskProvider.GetFileSize(newPath) != newFile.Size)
            {
                throw new FileNotFoundException("Optimized episode replacement disappeared or changed size", newPath);
            }

            var old = staged.OldFiles.Single();
            var oldPath = Path.Combine(localEpisode.Series.Path, old.EpisodeFile.RelativePath);
            if (oldPath == newPath)
            {
                throw new System.InvalidOperationException(
                    "Optimized replacement must not overwrite the original path");
            }

            var rootFolder = _diskProvider.GetParentFolder(localEpisode.Series.Path);
            var subfolder = rootFolder.GetRelativePath(_diskProvider.GetParentFolder(oldPath));

            // Registration and physical transfer both succeeded. Only now
            // may the old item be recycled and its obsolete DB row removed.
            if (_diskProvider.FileExists(oldPath))
            {
                old.RecycleBinPath = _recycleBinProvider.DeleteFile(oldPath, subfolder);
            }

            _mediaFileService.Delete(old.EpisodeFile, DeleteMediaFileReason.Upgrade);

            var previousRelativePath = newFile.RelativePath;
            if (ProtectedReplacementName.FinalPath(newPath) != newPath)
            {
                var finalized = ProtectedReplacementName.TryFinalize(
                    newPath,
                    newFile.Size,
                    _diskProvider,
                    path =>
                    {
                        newFile.RelativePath = localEpisode.Series.Path.GetRelativePath(path);
                        newFile.Path = path;
                        _mediaFileService.Update(newFile);
                    },
                    () => Path.Combine(localEpisode.Series.Path, _mediaFileService.Get(newFile.Id).RelativePath),
                    _logger);

                if (finalized)
                {
                    _extraService.MoveFilesAfterRename(localEpisode.Series, newFile);
                    _eventAggregator.PublishEvent(new EpisodeFileRenamedEvent(localEpisode.Series, newFile, newPath));
                }
                else
                {
                    newFile.RelativePath = previousRelativePath;
                    newFile.Path = newPath;
                }
            }
        }

        public EpisodeFileMoveResult UpgradeEpisodeFile(EpisodeFile episodeFile, LocalEpisode localEpisode, bool copyOnly = false)
        {
            var moveFileResult = new EpisodeFileMoveResult();
            var existingFiles = localEpisode.Episodes
                                            .Where(e => e.EpisodeFileId > 0)
                                            .Select(e => e.EpisodeFile.Value)
                                            .Where(e => e != null)
                                            .GroupBy(e => e.Id)
                                            .ToList();

            var rootFolder = _diskProvider.GetParentFolder(localEpisode.Series.Path);

            // If there are existing episode files and the root folder is missing, throw, so the old file isn't left behind during the import process.
            if (existingFiles.Any() && !_diskProvider.FolderExists(rootFolder))
            {
                throw new RootFolderNotFoundException($"Root folder '{rootFolder}' was not found.");
            }

            foreach (var existingFile in existingFiles)
            {
                var file = existingFile.First();
                var episodeFilePath = Path.Combine(localEpisode.Series.Path, file.RelativePath);
                var subfolder = rootFolder.GetRelativePath(_diskProvider.GetParentFolder(episodeFilePath));
                string recycleBinPath = null;

                if (_diskProvider.FileExists(episodeFilePath))
                {
                    _logger.Debug("Removing existing episode file: {0}", file);
                    recycleBinPath = _recycleBinProvider.DeleteFile(episodeFilePath, subfolder);
                }
                else
                {
                    _logger.Warn("Existing episode file missing from disk: {0}", episodeFilePath);
                }

                moveFileResult.OldFiles.Add(new DeletedEpisodeFile(file, recycleBinPath));
                _mediaFileService.Delete(file, DeleteMediaFileReason.Upgrade);
            }

            localEpisode.OldFiles = moveFileResult.OldFiles;

            if (copyOnly)
            {
                moveFileResult.EpisodeFile = _episodeFileMover.CopyEpisodeFile(episodeFile, localEpisode);
            }
            else
            {
                moveFileResult.EpisodeFile = _episodeFileMover.MoveEpisodeFile(episodeFile, localEpisode);
            }

            return moveFileResult;
        }
    }
}
