using System;
using System.Collections.Generic;
using System.IO;

using MediaVision.Common;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Common.Processes;
using MediaVision.Core.Backup;
using MediaVision.Core.Configuration;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Update.Commands;
using NLog;

namespace MediaVision.Core.Update
{
    public class InstallUpdateService : IExecute<ApplicationUpdateCommand>, IExecute<ApplicationUpdateCheckCommand>
    {
        private readonly ICheckUpdateService _checkUpdateService;
        private readonly Logger _logger;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IHttpClient _httpClient;
        private readonly IArchiveService _archiveService;
        private readonly IProcessProvider _processProvider;
        private readonly IVerifyUpdates _updateVerifier;
        private readonly IStartupContext _startupContext;
        private readonly IDeploymentInfoProvider _deploymentInfoProvider;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IRuntimeInfo _runtimeInfo;
        private readonly IBackupService _backupService;
        private readonly IOsInfo _osInfo;
        private readonly IMediaVisionReleaseChannelMapper _channelMapper;
        private readonly IMediaVisionContainerUpdateService _containerUpdateService;

        public InstallUpdateService(ICheckUpdateService checkUpdateService,
                                    IAppFolderInfo appFolderInfo,
                                    IManageCommandQueue commandQueueManager,
                                    IDiskProvider diskProvider,
                                    IDiskTransferService diskTransferService,
                                    IHttpClient httpClient,
                                    IArchiveService archiveService,
                                    IProcessProvider processProvider,
                                    IVerifyUpdates updateVerifier,
                                    IStartupContext startupContext,
                                    IDeploymentInfoProvider deploymentInfoProvider,
                                    IConfigFileProvider configFileProvider,
                                    IRuntimeInfo runtimeInfo,
                                    IBackupService backupService,
                                    IOsInfo osInfo,
                                    IMediaVisionReleaseChannelMapper channelMapper,
                                    IMediaVisionContainerUpdateService containerUpdateService,
                                    Logger logger)
        {
            if (configFileProvider == null)
            {
                throw new ArgumentNullException(nameof(configFileProvider));
            }

            _checkUpdateService = checkUpdateService;
            _appFolderInfo = appFolderInfo;
            _commandQueueManager = commandQueueManager;
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _httpClient = httpClient;
            _archiveService = archiveService;
            _processProvider = processProvider;
            _updateVerifier = updateVerifier;
            _startupContext = startupContext;
            _deploymentInfoProvider = deploymentInfoProvider;
            _configFileProvider = configFileProvider;
            _runtimeInfo = runtimeInfo;
            _backupService = backupService;
            _osInfo = osInfo;
            _channelMapper = channelMapper;
            _containerUpdateService = containerUpdateService;
            _logger = logger;
        }

        private bool InstallUpdate(UpdatePackage updatePackage, bool createBackup)
        {
            if (_containerUpdateService.IsManaged)
            {
                EnsureValidChannel(updatePackage);
                if (createBackup)
                {
                    _backupService.Backup(BackupType.Update);
                }
                else
                {
                    _logger.Warn("Operator explicitly disabled the pre-update database backup for this update.");
                }

                _logger.ProgressInfo(
                    "Requesting managed container update {0}.",
                    updatePackage.Version);
                _containerUpdateService.RequestUpdate(updatePackage);
                return true;
            }

            EnsureAppDataSafety();

            var startupFolder = _appFolderInfo.StartUpFolder;
            var uiFolder = Path.Combine(startupFolder, "UI");

            if (!_diskProvider.FolderWritable(startupFolder))
            {
                throw new UpdateFolderNotWritableException("Cannot install update because startup folder '{0}' is not writable by the user '{1}'.", startupFolder, Environment.UserName);
            }

            if (!_diskProvider.FolderWritable(uiFolder))
            {
                throw new UpdateFolderNotWritableException("Cannot install update because UI folder '{0}' is not writable by the user '{1}'.", uiFolder, Environment.UserName);
            }

            if (_appFolderInfo.StartUpFolder.EndsWith("_output"))
            {
                _logger.ProgressDebug("Running in developer environment, not updating.");
                return false;
            }

            using var progress = new NativeUpdateProgress(_appFolderInfo.AppDataFolder, updatePackage.Version.ToString());
            var tempFolder = _appFolderInfo.TempFolder;
            var updateSandboxFolder = _appFolderInfo.GetUpdateSandboxFolder();

            if (_diskProvider.GetTotalSize(tempFolder) < 1.Gigabytes())
            {
                _logger.Warn("Temporary location '{0}' has less than 1 GB free space, Media Vision may not be able to update itself.", tempFolder);
            }

            var packageDestination = Path.Combine(updateSandboxFolder, updatePackage.FileName);

            if (_diskProvider.FolderExists(updateSandboxFolder))
            {
                _logger.Info("Deleting old update files");
                _diskProvider.DeleteFolder(updateSandboxFolder, true);
            }

            progress.Report("Downloading verified update package");
            _logger.ProgressInfo("Downloading update {0}", updatePackage.Version);
            DownloadVerifiedSourcePackage(updatePackage, packageDestination);

            progress.Report("Verifying update package checksum");
            _logger.ProgressInfo("Verifying update package");

            if (!_updateVerifier.Verify(updatePackage, packageDestination))
            {
                _logger.Error("Update package is invalid");
                throw new UpdateVerificationFailedException("Update file '{0}' is invalid", packageDestination);
            }

            _logger.Info("Update package verified successfully");

            progress.Report("Extracting update package");
            _logger.ProgressInfo("Extracting Update package");
            _archiveService.Extract(packageDestination, updateSandboxFolder);
            _logger.Info("Update package extracted successfully");

            EnsureValidChannel(updatePackage);

            // The updater is moved into a separate /tmp directory before it
            // starts. Production LXCs have no global .NET runtime. A verified
            // archive may still be incorrectly packaged, as happened in
            // v1.5.12; reject it BEFORE backup, process exit or replacement.
            if (OsInfo.IsLinux)
            {
                var updaterDirectory = _appFolderInfo.GetUpdateClientFolder();
                var requiredPortableRuntime = new[]
                {
                    "libhostfxr.so",
                    "libhostpolicy.so",
                    "libcoreclr.so",
                    "libclrjit.so",
                    "System.Private.CoreLib.dll",
                    "MediaVision.Update.runtimeconfig.json"
                };
                foreach (var requiredName in requiredPortableRuntime)
                {
                    if (!_diskProvider.FileExists(Path.Combine(updaterDirectory, requiredName)))
                    {
                        throw new UpdateVerificationFailedException(
                            "Native updater is missing {0}; refusing unsafe update and leaving the current installation running.",
                            requiredName);
                    }
                }
            }

            if (createBackup)
            {
                progress.Report("Creating optional pre-update backup");
                _backupService.Backup(BackupType.Update);
            }
            else
            {
                _logger.Warn("Operator explicitly disabled the pre-update database backup for this update.");
            }

            progress.Report("Preparing detached updater");
            _logger.Info("Preparing client");
            _diskTransferService.TransferFolder(_appFolderInfo.GetUpdateClientFolder(), updateSandboxFolder, TransferMode.Move);

            var updateClientExePath = _appFolderInfo.GetUpdateClientExePath();

            if (!_diskProvider.FileExists(updateClientExePath))
            {
                _logger.Warn("Update client {0} does not exist, aborting update.", updateClientExePath);
                progress.Finish("failed", "Update client missing; update was not installed");
                return false;
            }

            // Set executable flag on update app
            if (OsInfo.IsOsx || OsInfo.IsLinux)
            {
                _diskProvider.SetFilePermissions(updateClientExePath, "755", null);
            }

            _logger.Info("Starting update client {0}", updateClientExePath);
            _logger.ProgressInfo("Media Vision will restart shortly.");

            progress.Report("Launching detached updater");
            try
            {
                var updater = _processProvider.Start(updateClientExePath, GetUpdaterArgs(updateSandboxFolder));
                progress.Handoff(updater);
            }
            catch
            {
                progress.Finish("failed", "Detached updater could not start");
                throw;
            }

            return true;
        }

        // Only release assets already matched against the official manifest
        // may be fetched through GitHub's public binary API. This avoids the
        // release-download gateway returning intermittent 504 responses.
        // The existing mandatory SHA-256 check still runs before extraction.
        private void DownloadVerifiedSourcePackage(UpdatePackage package, string destination)
        {
            if (package.GitHubAssetId > 0 &&
                Uri.TryCreate(package.Url, UriKind.Absolute, out var browserUrl) &&
                string.Equals(browserUrl.Scheme, "https", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(browserUrl.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
                browserUrl.AbsolutePath.StartsWith(
                    "/" + MediaVisionGitHubReleaseSource.OfficialRepository +
                    "/releases/download/",
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(
                    Uri.UnescapeDataString(Path.GetFileName(browserUrl.AbsolutePath)),
                    package.FileName,
                    StringComparison.Ordinal))
            {
                try
                {
                    var assetRequest = new HttpRequestBuilder(
                            MediaVisionGitHubReleaseSource.GetPublicAssetApiUrl(
                                package.GitHubAssetId))
                        .SetHeader("Accept", "application/octet-stream")
                        .SetHeader("X-GitHub-Api-Version", "2022-11-28")
                        .SetHeader("User-Agent", "Media-Vision")
                        .AllowRedirect()
                        .Build();

                    _logger.Debug(
                        "Downloading verified GitHub asset {0} through public asset API",
                        package.GitHubAssetId);
                    _httpClient.DownloadFile(assetRequest, destination);
                    return;
                }
                catch (HttpException ex)
                {
                    _logger.Warn(
                        "GitHub asset API returned HTTP {0}; trying release download URL.",
                        (int)ex.Response.StatusCode);
                }
                catch (System.Net.WebException ex)
                {
                    _logger.Warn(
                        "GitHub asset API transport failed ({0}); trying release download URL.",
                        ex.Status);
                }
            }

            _logger.Debug("Downloading update package from [{0}] to [{1}]", package.Url, destination);
            _httpClient.DownloadFile(package.Url, destination);
        }

        private void EnsureValidChannel(UpdatePackage package)
        {
            // Validate the package channel without silently substituting
            // another release stream or manager's operational settings.
            var normalizedPackageChannel = _channelMapper.GetChannel(package.Branch);
            if (!string.Equals(normalizedPackageChannel, "stable", StringComparison.Ordinal) ||
                !string.Equals(package.Branch, "stable", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Only verified Stable updates can be installed.");
            }

            var configuredValue = _configFileProvider.Branch;
            var currentChannel = _channelMapper.GetChannel(configuredValue);

            if (string.Equals(package.Branch, currentChannel, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                _logger.Info("Update channel [{0}] is being changed to [{1}]", currentChannel, package.Branch);
                var config = new Dictionary<string, object>();
                config["Branch"] = package.Branch;
                _configFileProvider.SaveConfigDictionary(config);
            }
            catch (Exception e)
            {
                _logger.Error(e, "Couldn't change the update channel from [{0}] to [{1}].", currentChannel, package.Branch);
            }
        }

        private string GetUpdaterArgs(string updateSandboxFolder)
        {
            var processId = _processProvider.GetCurrentProcess().Id.ToString();
            var executingApplication = _runtimeInfo.ExecutingApplication;

            return string.Join(" ", processId, updateSandboxFolder.TrimEnd(Path.DirectorySeparatorChar).WrapInQuotes(), executingApplication.WrapInQuotes(), _startupContext.PreservedArguments);
        }

        private void EnsureAppDataSafety()
        {
            if (_appFolderInfo.StartUpFolder.IsParentPath(_appFolderInfo.AppDataFolder) ||
                _appFolderInfo.StartUpFolder.PathEquals(_appFolderInfo.AppDataFolder))
            {
                throw new UpdateFailedException("Your Media Vision configuration '{0}' is being stored in application folder '{1}' which will cause data lost during the upgrade. Please remove any symlinks or redirects before trying again.", _appFolderInfo.AppDataFolder, _appFolderInfo.StartUpFolder);
            }
        }

        private UpdatePackage GetUpdatePackage(CommandTrigger updateTrigger, bool installMajorUpdate)
        {
            _logger.ProgressDebug("Checking for updates");

            var latestAvailable = _checkUpdateService.AvailableUpdate();

            if (latestAvailable == null)
            {
                _logger.ProgressDebug("No update available");
                return null;
            }

            if (latestAvailable.Version.Major > BuildInfo.Version.Major && !installMajorUpdate)
            {
                _logger.ProgressInfo("Unable to install major update, please update update manually from System: Updates");
                return null;
            }

            if (!_configFileProvider.UpdateAutomatically && updateTrigger != CommandTrigger.Manual)
            {
                _logger.ProgressDebug("Auto-update not enabled, not installing available update.");
                return null;
            }

            if (_configFileProvider.UpdateMechanism == UpdateMechanism.BuiltIn && _deploymentInfoProvider.PackageUpdateMechanism == UpdateMechanism.Docker)
            {
                _logger.ProgressDebug("Built-In updater disabled inside a docker container. Please update the container image.");
                return null;
            }

            // Safety net, ConfigureUpdateMechanism should take care of invalid settings
            if (_configFileProvider.UpdateMechanism == UpdateMechanism.BuiltIn && _deploymentInfoProvider.IsExternalUpdateMechanism)
            {
                _logger.ProgressDebug("Built-In updater disabled, please use {0} to install", _deploymentInfoProvider.PackageUpdateMechanism);
                return null;
            }
            else if (_deploymentInfoProvider.IsExternalUpdateMechanism)
            {
                _logger.ProgressDebug("Update available, please use {0} to install", _deploymentInfoProvider.PackageUpdateMechanism);
                return null;
            }

            return latestAvailable;
        }

        public void Execute(ApplicationUpdateCheckCommand message)
        {
            if (GetUpdatePackage(message.Trigger, true) != null)
            {
                _commandQueueManager.Push(new ApplicationUpdateCommand(), trigger: message.Trigger);
            }
        }

        public void Execute(ApplicationUpdateCommand message)
        {
            var latestAvailable = GetUpdatePackage(message.Trigger, message.InstallMajorUpdate);

            if (latestAvailable != null)
            {
                try
                {
                    InstallUpdate(latestAvailable, message.CreateBackup != false);

                    if (_containerUpdateService.IsManaged)
                    {
                        _logger.ProgressDebug(
                            "Media Vision host updater will recreate the container to apply the update");
                    }
                    else
                    {
                        _logger.ProgressDebug("Restarting Media Vision to apply updates");
                    }
                }
                catch (UpdateFolderNotWritableException ex)
                {
                    _logger.Error(ex, "Update process failed");
                    throw new CommandFailedException("Startup folder not writable by user '{0}'", ex, Environment.UserName);
                }
                catch (UpdateVerificationFailedException ex)
                {
                    _logger.Error(ex, "Update process failed");
                    throw new CommandFailedException("Downloaded update package is corrupt", ex);
                }
                catch (UpdateFailedException ex)
                {
                    _logger.Error(ex, "Update process failed");
                    throw new CommandFailedException(ex);
                }
            }
        }
    }
}
