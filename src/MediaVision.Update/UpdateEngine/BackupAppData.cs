using System;
using System.Data.SQLite;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using NLog;

namespace MediaVision.Update.UpdateEngine
{
    public interface IBackupAppData
    {
        void Backup();
        void Restore();
        void SetProgress(NativeUpdateProgress progress);
    }

    public class BackupAppData : IBackupAppData
    {
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;
        private NativeUpdateProgress _progress;

        public BackupAppData(IAppFolderInfo appFolderInfo,
                             IDiskProvider diskProvider,
                             IDiskTransferService diskTransferService,
                             Logger logger)
        {
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _logger = logger;
        }

        public void SetProgress(NativeUpdateProgress progress) => _progress = progress;

        public void Backup()
        {
            _logger.Info("Backing up Media Vision appdata (database/config)");
            var backupFolderAppData = _appFolderInfo.GetUpdateBackUpAppDataFolder();

            if (_diskProvider.FolderExists(backupFolderAppData))
            {
                _diskProvider.EmptyFolder(backupFolderAppData);
            }
            else
            {
                _diskProvider.CreateFolder(backupFolderAppData);
            }

            try
            {
                _diskTransferService.TransferFile(
                    _appFolderInfo.GetConfigPath(),
                    _appFolderInfo.GetUpdateBackupConfigFile(),
                    TransferMode.Copy);

                _progress?.Report("Opening rollback database snapshot");
                BackupDatabase(
                    _appFolderInfo.GetDatabase(),
                    _appFolderInfo.GetUpdateBackupDatabase());

                // The update rollback snapshot must be as complete as the
                // application's normal reinstall backup, excluding volatile
                // diagnostics and intentionally external media libraries.
                _progress?.Report("Backing up local artwork and persistent files");
                PersistentAppDataSnapshot.Backup(
                    _appFolderInfo.AppDataFolder,
                    backupFolderAppData);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Could not create Media Vision rollback appdata backup.");
                throw;
            }
        }

        public void Restore()
        {
            var backupConfig = _appFolderInfo.GetUpdateBackupConfigFile();
            var backupDatabase = _appFolderInfo.GetUpdateBackupDatabase();

            if (!_diskProvider.FileExists(backupConfig))
            {
                throw new FileNotFoundException("Media Vision rollback config backup is missing.", backupConfig);
            }

            if (!_diskProvider.FileExists(backupDatabase))
            {
                throw new FileNotFoundException("Media Vision rollback database backup is missing.", backupDatabase);
            }

            _logger.Warn("Restoring Media Vision appdata from the pre-update rollback snapshot.");

            // Preflight the completed, checksummed persistent-state snapshot
            // before changing live SQLite and config.xml files. The extra
            // rollback itself is locally staged and transactional.
            PersistentAppDataSnapshot.Restore(
                _appFolderInfo.AppDataFolder,
                _appFolderInfo.GetUpdateBackUpAppDataFolder());

            SQLiteConnection.ClearAllPools();

            var database = _appFolderInfo.GetDatabase();
            var wal = database + "-wal";
            var shm = database + "-shm";

            if (_diskProvider.FileExists(wal))
            {
                _diskProvider.DeleteFile(wal);
            }

            if (_diskProvider.FileExists(shm))
            {
                _diskProvider.DeleteFile(shm);
            }

            _diskTransferService.TransferFile(
                backupConfig,
                _appFolderInfo.GetConfigPath(),
                TransferMode.Copy,
                overwrite: true);
            _diskTransferService.TransferFile(
                backupDatabase,
                database,
                TransferMode.Copy,
                overwrite: true);

            SQLiteConnection.ClearAllPools();
        }

        private void BackupDatabase(string sourcePath, string backupPath)
        {
            var sourceBuilder = new SQLiteConnectionStringBuilder
            {
                DataSource = sourcePath,
                Version = 3
            };
            var backupBuilder = new SQLiteConnectionStringBuilder
            {
                DataSource = backupPath,
                Version = 3,
                JournalMode = SQLiteJournalModeEnum.Truncate
            };

            using var sourceConnection = new SQLiteConnection(sourceBuilder.ToString());
            using var backupConnection = new SQLiteConnection(backupBuilder.ToString());

            sourceConnection.Open();
            backupConnection.Open();

            SqliteSnapshotProgress.Copy(sourceConnection, backupConnection, (copied, total, retry) =>
                _progress?.Report(retry ? "Waiting for SQLite backup access" : "Backing up rollback database", copied, total));

            using (var command = backupConnection.CreateCommand())
            {
                command.CommandText = "pragma journal_mode=truncate";
                command.ExecuteNonQuery();
            }

            SQLiteConnection.ClearAllPools();
        }
    }
}
