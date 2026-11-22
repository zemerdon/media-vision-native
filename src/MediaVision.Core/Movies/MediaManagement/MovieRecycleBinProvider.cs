using System;
using System.Collections.Generic;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles.EpisodeImport;
using MediaVision.Core.Messaging.Commands;
using NLog;

namespace MediaVision.Core.Movies.MediaManagement
{
    public interface IMovieRecycleBinProvider
    {
        void DeleteFolder(string path);
        string DeleteFile(string path, string subfolder = "");
        void Cleanup();
    }

    public class MovieRecycleBinProvider :
        IMovieRecycleBinProvider,
        IExecute<CleanUpMovieRecycleBinCommand>
    {
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDiskProvider _diskProvider;
        private readonly IMovieMediaManagementConfigService _configService;
        private readonly Logger _logger;

        public MovieRecycleBinProvider(
            IDiskTransferService diskTransferService,
            IDiskProvider diskProvider,
            IMovieMediaManagementConfigService configService,
            Logger logger)
        {
            _diskTransferService = diskTransferService;
            _diskProvider = diskProvider;
            _configService = configService;
            _logger = logger;
        }

        public void DeleteFolder(string path)
        {
            _logger.Info("Attempting to send Movie folder '{0}' to Movie recycling bin", path);
            var recycleBin = (_configService.GetConfig() ?? MovieMediaManagementConfig.Default).RecycleBin;

            if (recycleBin.IsNullOrWhiteSpace())
            {
                _logger.Info("Movie recycling bin is not configured; deleting permanently: {0}", path);
                _diskProvider.DeleteFolder(path, true);
                return;
            }

            var destination = Path.Combine(recycleBin, new DirectoryInfo(path).Name);
            _logger.Debug("Moving Movie folder '{0}' to '{1}'", path, destination);
            _diskTransferService.TransferFolder(path, destination, TransferMode.Move);
            _diskProvider.FolderSetLastWriteTime(destination, DateTime.UtcNow);

            foreach (var file in _diskProvider.GetFiles(destination, true))
            {
                SetLastWriteTime(file, DateTime.UtcNow);
            }
        }

        public string DeleteFile(string path, string subfolder = "")
        {
            _logger.Debug("Attempting to send Movie file '{0}' to Movie recycling bin", path);
            var recycleBin = (_configService.GetConfig() ?? MovieMediaManagementConfig.Default).RecycleBin;

            if (recycleBin.IsNullOrWhiteSpace())
            {
                if (OsInfo.IsWindows)
                {
                    _logger.Debug(_diskProvider.GetFileAttributes(path));
                }

                _logger.Info("Movie recycling bin is not configured; deleting permanently: {0}", path);
                _diskProvider.DeleteFile(path);
                return null;
            }

            var fileInfo = new FileInfo(path);
            var destinationFolder = Path.Combine(recycleBin, subfolder);
            var destination = Path.Combine(destinationFolder, fileInfo.Name);

            try
            {
                _diskProvider.CreateFolder(destinationFolder);
            }
            catch (IOException ex)
            {
                _logger.Error(
                    ex,
                    "Unable to create Movie recycle-bin folder '{0}' for '{1}'",
                    destinationFolder,
                    fileInfo.Name);
                throw new RecycleBinException(
                    $"Unable to create the folder '{destinationFolder}' in the Movie recycling bin for the file '{fileInfo.Name}'",
                    ex);
            }

            var index = 1;
            while (_diskProvider.FileExists(destination))
            {
                index++;

                destination = fileInfo.Extension.IsNullOrWhiteSpace()
                    ? Path.Combine(destinationFolder, fileInfo.Name + "_" + index)
                    : Path.Combine(
                        destinationFolder,
                        Path.GetFileNameWithoutExtension(fileInfo.Name) + "_" + index + fileInfo.Extension);
            }

            try
            {
                _diskTransferService.TransferFile(path, destination, TransferMode.Move);
            }
            catch (IOException ex)
            {
                _logger.Error(
                    ex,
                    "Unable to move Movie file '{0}' to Movie recycling bin '{1}'",
                    path,
                    destination);
                throw new RecycleBinException(
                    $"Unable to move '{path}' to the Movie recycling bin: '{destination}'",
                    ex);
            }

            SetLastWriteTime(destination, DateTime.UtcNow);
            return destination;
        }

        public void Cleanup()
        {
            var config = _configService.GetConfig() ?? MovieMediaManagementConfig.Default;

            if (config.RecycleBin.IsNullOrWhiteSpace())
            {
                _logger.Info("Movie recycling bin is not configured; cleanup skipped.");
                return;
            }

            if (config.RecycleBinCleanupDays == 0)
            {
                _logger.Info("Automatic Movie recycle-bin cleanup is disabled.");
                return;
            }

            var removedFiles = new List<string>();

            foreach (var file in _diskProvider.GetFiles(config.RecycleBin, true))
            {
                if (_diskProvider.FileGetLastWrite(file).AddDays(config.RecycleBinCleanupDays) > DateTime.UtcNow)
                {
                    continue;
                }

                try
                {
                    _diskProvider.DeleteFile(file);
                    removedFiles.Add(file);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger.Error(
                        ex,
                        "Unable to delete expired Movie recycle-bin file: {0}",
                        file);
                }
            }

            _diskProvider.RemoveEmptySubfolders(config.RecycleBin);
            _logger.Debug(
                "Movie recycling bin cleanup completed. Removed {0} file(s).",
                removedFiles.Count);
        }

        public void Execute(CleanUpMovieRecycleBinCommand message)
        {
            Cleanup();
        }

        private void SetLastWriteTime(string file, DateTime dateTime)
        {
            try
            {
                _diskProvider.FileSetLastWriteTime(file, dateTime);
            }
            catch (IOException ex)
            {
                _logger.Warn(ex, "Failed to set last write time for Movie recycle-bin file: {0}", file);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.Warn(ex, "Failed to set last write time for Movie recycle-bin file: {0}", file);
            }
        }
    }
}
