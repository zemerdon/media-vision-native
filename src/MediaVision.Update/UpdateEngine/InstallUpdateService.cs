using System;
using System.IO;
using System.Threading;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Common.Processes;
using NLog;

namespace MediaVision.Update.UpdateEngine
{
    public interface IInstallUpdateService
    {
        void Start(string installationFolder, int processId);
    }

    public class InstallUpdateService : IInstallUpdateService
    {
        private static readonly TimeSpan HealthTimeout = TimeSpan.FromSeconds(30);

        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDetectApplicationType _detectApplicationType;
        private readonly IDetectExistingVersion _detectExistingVersion;
        private readonly ITerminateMediaVision _terminateMediaVision;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IBackupAndRestore _backupAndRestore;
        private readonly IBackupAppData _backupAppData;
        private readonly IStartMediaVision _startMediaVision;
        private readonly IUpdateHealthCheck _updateHealthCheck;
        private readonly IProcessProvider _processProvider;
        private readonly Logger _logger;

        public InstallUpdateService(IDiskProvider diskProvider,
                                    IDiskTransferService diskTransferService,
                                    IDetectApplicationType detectApplicationType,
                                    IDetectExistingVersion detectExistingVersion,
                                    ITerminateMediaVision terminateMediaVision,
                                    IAppFolderInfo appFolderInfo,
                                    IBackupAndRestore backupAndRestore,
                                    IBackupAppData backupAppData,
                                    IStartMediaVision startMediaVision,
                                    IUpdateHealthCheck updateHealthCheck,
                                    IProcessProvider processProvider,
                                    Logger logger)
        {
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _detectApplicationType = detectApplicationType;
            _detectExistingVersion = detectExistingVersion;
            _terminateMediaVision = terminateMediaVision;
            _appFolderInfo = appFolderInfo;
            _backupAndRestore = backupAndRestore;
            _backupAppData = backupAppData;
            _startMediaVision = startMediaVision;
            _updateHealthCheck = updateHealthCheck;
            _processProvider = processProvider;
            _logger = logger;
        }

        private void Verify(string targetFolder, int processId)
        {
            _logger.Info("Verifying requirements before update...");

            if (string.IsNullOrWhiteSpace(targetFolder))
            {
                throw new ArgumentException("Target folder can not be null or empty");
            }

            if (!_diskProvider.FolderExists(targetFolder))
            {
                throw new DirectoryNotFoundException("Target folder doesn't exist " + targetFolder);
            }

            if (processId < 1)
            {
                throw new ArgumentException("Invalid process ID: " + processId);
            }

            if (!_processProvider.Exists(processId))
            {
                throw new ArgumentException("Process with ID doesn't exist " + processId);
            }

            _logger.Info("Verifying update folder");

            if (!_diskProvider.FolderExists(_appFolderInfo.GetUpdatePackageFolder()))
            {
                throw new DirectoryNotFoundException("Update folder doesn't exist " + _appFolderInfo.GetUpdatePackageFolder());
            }
        }

        public void Start(string installationFolder, int processId)
        {
            _logger.Info("Installation Folder: {0}", installationFolder);
            _logger.Info(
                "Updating Media Vision from version {0} to version {1}",
                _detectExistingVersion.GetExistingVersion(installationFolder),
                BuildInfo.Version);

            Verify(installationFolder, processId);

            if (installationFolder.EndsWith(@"\bin\MediaVision") ||
                installationFolder.EndsWith(@"/bin/MediaVision"))
            {
                installationFolder = installationFolder.GetParentPath();
                _logger.Info("Fixed Installation Folder: {0}", installationFolder);
            }

            var appType = _detectApplicationType.GetAppType();
            var backupCreated = false;
            using var progress = new NativeUpdateProgress(_appFolderInfo.AppDataFolder, BuildInfo.Version.ToString(), true);
            _backupAppData.SetProgress(progress);

            _processProvider.FindProcessByName(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME);
            _processProvider.FindProcessByName(ProcessProvider.MEDIA_VISION_PROCESS_NAME);

            if (OsInfo.IsWindows)
            {
                _terminateMediaVision.Terminate(processId);
            }

            try
            {
                progress.Report("Backing up installed application");
                _backupAndRestore.Backup(installationFolder);
                progress.Report("Backing up configuration and database");
                _backupAppData.Backup();
                backupCreated = true;

                if (OsInfo.IsWindows &&
                    (_processProvider.Exists(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME) ||
                     _processProvider.Exists(ProcessProvider.MEDIA_VISION_PROCESS_NAME)))
                {
                    throw new InvalidOperationException(
                        "Media Vision restarted before the update files were installed.");
                }

                progress.Report("Installing application files");
                _logger.Info("Copying new Media Vision files to target folder");
                _diskTransferService.MirrorFolder(
                    _appFolderInfo.GetUpdatePackageFolder(),
                    installationFolder);

                if (OsInfo.IsOsx || OsInfo.IsLinux)
                {
                    _diskProvider.SetFilePermissions(
                        Path.Combine(installationFolder, "MediaVision"),
                        "755",
                        null);
                    _diskProvider.SetFilePermissions(
                        Path.Combine(installationFolder, "ffprobe"),
                        "755",
                        null);
                }

                progress.Report("Restarting Media Vision");
                RestartUpdatedApplication(appType, installationFolder, processId);
                progress.Report("Verifying installed version and health");

                if (!_updateHealthCheck.WaitForUpdatedBuild(HealthTimeout))
                {
                    throw new InvalidOperationException(
                        "Updated Media Vision did not become healthy with the expected build after restart.");
                }

                _logger.Info("Media Vision update restart health verification succeeded.");
                progress.Finish("completed", "Update completed and health verified");
            }
            catch (Exception updateException)
            {
                if (!backupCreated)
                {
                    throw;
                }

                _logger.Error(
                    updateException,
                    "Media Vision update failed after the rollback snapshot was created. Restoring the previous installation.");

                try
                {
                    progress.Report("Restoring previous installation");
                    Rollback(installationFolder, processId, appType);
                    progress.Finish("rolledBack", "Update failed; previous installation restored and verified");
                }
                catch (Exception rollbackException)
                {
                    progress.Finish("failed", "Update and rollback failed; inspect update logs");
                    throw new AggregateException(
                        "Media Vision update failed and rollback could not restore a healthy prior installation.",
                        updateException,
                        rollbackException);
                }

                throw;
            }
        }

        private void RestartUpdatedApplication(
            AppType appType,
            string installationFolder,
            int processId)
        {
            if (OsInfo.IsWindows)
            {
                _startMediaVision.Start(appType, installationFolder);
                return;
            }

            _terminateMediaVision.Terminate(processId);

            _logger.Info("Waiting for external Media Vision auto-restart.");

            for (var i = 0; i < 10; i++)
            {
                Thread.Sleep(1000);

                if (_processProvider.Exists(ProcessProvider.MEDIA_VISION_PROCESS_NAME) ||
                    _processProvider.Exists(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME))
                {
                    _logger.Info("Media Vision was restarted by an external process.");
                    return;
                }
            }

            _startMediaVision.Start(appType, installationFolder);
        }

        private void Rollback(
            string installationFolder,
            int processId,
            AppType appType)
        {
            _logger.Warn("Rolling back Media Vision to the pre-update installation.");

            _terminateMediaVision.Terminate(processId);
            _backupAndRestore.Restore(installationFolder);
            _backupAppData.Restore();

            if (!_processProvider.Exists(ProcessProvider.MEDIA_VISION_PROCESS_NAME) &&
                !_processProvider.Exists(ProcessProvider.MEDIA_VISION_CONSOLE_PROCESS_NAME))
            {
                _startMediaVision.Start(appType, installationFolder);
            }

            if (!_updateHealthCheck.WaitForHealthy(HealthTimeout))
            {
                throw new InvalidOperationException(
                    "Rollback completed but the previous Media Vision installation did not become healthy.");
            }

            _logger.Info("Media Vision rollback restored a healthy prior installation.");
        }
    }
}
