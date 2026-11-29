#pragma warning disable SA1503, SA1117
#pragma warning disable SA1117, SA1107, SA1502, CA5389
#pragma warning disable SA1513
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using MediaVision.Common;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Configuration;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Commands;
using NLog;

namespace MediaVision.Core.Backup
{
    public interface IBackupService
    {
        void Backup(BackupType backupType);
        void Backup(BackupType backupType, bool includeMediaCover, bool includeCustomState);
        string BackupPortable(string recoveryDirectory, bool includeMediaCover,
            bool includeCustomState);
        List<Backup> GetBackups();
        void Restore(string backupFileName);
        void Restore(string backupFileName, bool includeMediaCover, bool includeCustomState);
        string GetBackupFolder();
        string GetBackupFolder(BackupType backupType);
    }

    public class BackupService : IBackupService, IExecute<BackupCommand>
    {
        private readonly IMainDatabase _maindDb;
        private readonly IMakeDatabaseBackup _makeDatabaseBackup;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDiskProvider _diskProvider;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IArchiveService _archiveService;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        private string _backupTempFolder;

        public static readonly Regex BackupFileRegex = new Regex(@"(nzbdrone|sonarr|media-vision)_backup_(v[0-9.]+_)?[._0-9]+\.zip", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public BackupService(IMainDatabase maindDb,
                             IMakeDatabaseBackup makeDatabaseBackup,
                             IDiskTransferService diskTransferService,
                             IDiskProvider diskProvider,
                             IAppFolderInfo appFolderInfo,
                             IArchiveService archiveService,
                             IConfigService configService,
                             Logger logger)
        {
            _maindDb = maindDb;
            _makeDatabaseBackup = makeDatabaseBackup;
            _diskTransferService = diskTransferService;
            _diskProvider = diskProvider;
            _appFolderInfo = appFolderInfo;
            _archiveService = archiveService;
            _configService = configService;
            _logger = logger;

            _backupTempFolder = Path.Combine(_appFolderInfo.TempFolder, "media-vision_backup");
        }

        public void Backup(BackupType backupType)
        {
            Backup(backupType, true, true);
        }

        public void Backup(BackupType backupType, bool includeMediaCover,
            bool includeCustomState)
        {
            BackupInternal(backupType, GetBackupFolder(backupType),
                includeMediaCover, includeCustomState);
        }

        // A browser export retains ONLY a completed Core ZIP in the bounded,
        // expiring recovery-job directory. It never creates the final outer
        // recovery ZIP on the Core host, and it never leaves a manual backup.
        public string BackupPortable(string recoveryDirectory,
            bool includeMediaCover, bool includeCustomState)
        {
            var root = Path.GetFullPath(_appFolderInfo.GetAppDataPath());
            var safeRoot = Path.Combine(root, "Backups", "component-recovery") +
                Path.DirectorySeparatorChar;
            var destination = Path.GetFullPath(recoveryDirectory);
            if (!destination.StartsWith(safeRoot, StringComparison.Ordinal) ||
                !Directory.Exists(destination) ||
                new[]
                {
                    root,
                    Path.Combine(root, "Backups"),
                    Path.Combine(root, "Backups", "component-recovery"),
                    destination
                }.Any(folder =>
                    (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0))
            {
                throw new ArgumentException("Invalid temporary recovery destination.");
            }

            return BackupInternal(BackupType.Manual, destination,
                includeMediaCover, includeCustomState);
        }

        private string BackupInternal(BackupType backupType, string backupFolder,
            bool includeMediaCover, bool includeCustomState)
        {
            lock (BackupOperationGate.Sync)
            {
            BackupProgressTracker.Start("backup", "Preparing backup");
            try
            {
            _logger.ProgressInfo("Starting Backup");

            _diskProvider.EnsureFolder(_backupTempFolder);
            _diskProvider.EnsureFolder(backupFolder);

            if (!_diskProvider.FolderWritable(backupFolder))
            {
                throw new UnauthorizedAccessException($"Backup folder {backupFolder} is not writable");
            }

            var dateNow = DateTime.Now;
            var backupStem = $"media-vision_backup_v{BuildInfo.Version}_{dateNow:yyyy.MM.dd_HH.mm.ss.fffffff}";
            var backupPath = Path.Combine(backupFolder, backupStem + ".zip");
            var collision = 1;

            while (_diskProvider.FileExists(backupPath))
            {
                backupPath = Path.Combine(backupFolder, $"{backupStem}.{collision++}.zip");
            }

            Cleanup();

            if (backupType != BackupType.Manual)
            {
                CleanupOldBackups(backupType);
            }

            BackupProgressTracker.Step("Saving configuration");
            BackupConfigFile();
            BackupProgressTracker.Step("Creating consistent Series and Movies database snapshot");
            BackupDatabase();
            CreateVersionInfo(dateNow);

            _logger.ProgressDebug("Creating backup zip");

            // Delete journal file created during database backup
            _diskProvider.DeleteFile(Path.Combine(_backupTempFolder, "media-vision.db-journal"));

            // Write to an unlisted partial path until the entire persistent
            // state has been captured. An interrupted backup must never
            // appear as a valid restorable ZIP in the UI.
            var partialPath = backupPath + ".partial";
            try
            {
                BackupProgressTracker.Step("Compressing Core database and configuration");
                _archiveService.CreateZip(partialPath, _diskProvider.GetFiles(_backupTempFolder, false));
                BackupProgressTracker.Step("Measuring selected local application data");
                FullStateBackup.Append(partialPath, _appFolderInfo.GetAppDataPath(),
                    includeMediaCover, includeCustomState,
                    (phase, processed, total) =>
                        BackupProgressTracker.Report(phase, processed, total));
                BackupProgressTracker.Step("Finalising verified Core backup");
                File.Move(partialPath, backupPath);
            }
            finally
            {
                if (File.Exists(partialPath))
                {
                    File.Delete(partialPath);
                }
                Cleanup();
            }

            BackupProgressTracker.Finish("Core backup completed");
            return backupPath;
            }
            catch
            {
                BackupProgressTracker.Fail();
                throw;
            }
            }
        }

        public List<Backup> GetBackups()
        {
            var backups = new List<Backup>();

            foreach (var backupType in Enum.GetValues(typeof(BackupType)).Cast<BackupType>())
            {
                var folder = GetBackupFolder(backupType);

                if (_diskProvider.FolderExists(folder))
                {
                    backups.AddRange(GetBackupFiles(folder).Select(b => new Backup
                                                                        {
                                                                            Name = Path.GetFileName(b),
                                                                            Type = backupType,
                                                                            Size = _diskProvider.GetFileSize(b),
                                                                            Time = _diskProvider.FileGetLastWrite(b)
                                                                        }));
                }
            }

            return backups;
        }

        public void Restore(string backupFileName)
        {
            Restore(backupFileName, true, true);
        }

        public void Restore(string backupFileName, bool includeMediaCover,
            bool includeCustomState)
        {
            lock (BackupOperationGate.Sync)
            {
            BackupProgressTracker.Start("restore", "Validating Core backup");
            try
            {
            if (backupFileName.EndsWith(".zip"))
            {
                var temporaryPath = Path.Combine(_appFolderInfo.TempFolder, "media-vision_backup_restore");

                try
                {
                    ValidateBackupArchive(backupFileName);
                    BackupProgressTracker.Step("Extracting validated Core backup");
                    ExtractWithProgress(backupFileName, temporaryPath);

                    var files = _diskProvider.GetFiles(temporaryPath, false).ToList();
                    var databaseFile = files.FirstOrDefault(file =>
                        Path.GetFileName(file).Equals("media-vision.db", StringComparison.InvariantCultureIgnoreCase)) ??
                        files.FirstOrDefault(file =>
                            Path.GetFileName(file).Equals("sonarr.db", StringComparison.InvariantCultureIgnoreCase)) ??
                        files.FirstOrDefault(file =>
                            Path.GetFileName(file).Equals("nzbdrone.db", StringComparison.InvariantCultureIgnoreCase));

                    // A config-only archive must never be accepted as a database
                    // restore or overwrite the running configuration.
                    if (databaseFile == null)
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive does not contain a database file");
                    }

                    BackupProgressTracker.Step("Verifying Series and Movies SQLite database");
                    ValidateBackupDatabase(databaseFile);

                    var configFile = files.FirstOrDefault(file =>
                        Path.GetFileName(file).Equals("Config.xml", StringComparison.InvariantCultureIgnoreCase));

                    // A malformed configuration must not be allowed to
                    // overwrite active settings or stage a database restore.
                    if (configFile != null)
                    {
                        BackupProgressTracker.Step("Validating configuration");
                        ValidateBackupConfig(configFile);
                    }

                    BackupProgressTracker.Step("Staging Core database for restart");
                    _diskProvider.MoveFile(databaseFile, _appFolderInfo.GetDatabaseRestore(), true);

                    if (configFile != null)
                    {
                        _diskProvider.MoveFile(configFile, _appFolderInfo.GetConfigPath(), true);
                    }

                    // Legacy database/config-only backups remain supported.
                    // New archives also restore complete local artwork and
                    // custom state; stale cached files are not left behind.
                    BackupProgressTracker.Step("Restoring selected local artwork and persistent files");
                    FullStateBackup.RestoreExtras(temporaryPath, _appFolderInfo.GetAppDataPath(),
                        includeMediaCover, includeCustomState,
                        (phase, processed, total) =>
                            BackupProgressTracker.Report(phase, processed, total));
                }
                finally
                {
                    if (_diskProvider.FolderExists(temporaryPath))
                    {
                        _diskProvider.DeleteFolder(temporaryPath, true);
                    }
                }

                BackupProgressTracker.Finish("Core restore complete; restart required");
                return;
            }

            BackupProgressTracker.Step("Validating legacy Core database");
            ValidateBackupDatabase(backupFileName);
            _diskProvider.MoveFile(backupFileName, _appFolderInfo.GetDatabaseRestore(), true);
            BackupProgressTracker.Finish("Core database staged; restart required");
            }
            catch
            {
                BackupProgressTracker.Fail();
                throw;
            }
            }
        }

        private static void ExtractWithProgress(string archiveFile, string temporaryPath)
        {
            // ValidateBackupArchive has already checked allowed names, duplicates
            // and expanded-byte limits before creating any files.
            if (Directory.Exists(temporaryPath))
                Directory.Delete(temporaryPath, true);
            Directory.CreateDirectory(temporaryPath);

            using var zip = ZipFile.OpenRead(archiveFile);
            var total = zip.Entries.Where(entry => entry.Name.Length > 0)
                .Sum(entry => entry.Length);
            long processed = 0;
            foreach (var entry in zip.Entries)
            {
                if (entry.Name.Length == 0) continue;
                if (!FullStateBackup.IsAllowedArchiveEntry(entry.FullName))
                    throw new InvalidDataException("Unsafe archive entry.");
                var destination = Path.Combine(temporaryPath,
                    entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var src = entry.Open();
                using var dest = new FileStream(destination, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None);
                var buffer = new byte[256 * 1024];
                int count;
                while ((count = src.Read(buffer, 0, buffer.Length)) != 0)
                {
                    dest.Write(buffer, 0, count);
                    processed += count;
                    BackupProgressTracker.Report("Extracting Core backup", processed, total);
                }
            }
            BackupProgressTracker.Report("Core archive extracted", total, total);
        }

        internal static void ValidateBackupArchive(string backupFileName)
        {
            // Verify ZIP metadata before ArchiveService decompresses or writes
            // anything to disk. Legitimate Media Vision backups contain
            // only a handful of root-level files, including one SQLite database.
            const int maximumEntries = 150004;
            const long maximumExpandedBytes = 20L * 1024 * 1024 * 1024;

            try
            {
                using var archive = ZipFile.OpenRead(backupFileName);
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long expandedBytes = 0;
                var entries = 0;

                foreach (var entry in archive.Entries)
                {
                    entries++;

                    // Even zero-length directory entries consume archive
                    // metadata and must count toward the extraction limit.
                    if (entries > maximumEntries)
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive exceeds safe extraction limits");
                    }

                    if (entry.Name.Length == 0)
                    {
                        continue;
                    }

                    if (entry.Length < 0 ||
                        entry.Length > maximumExpandedBytes - expandedBytes)
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive exceeds safe extraction limits");
                    }

                    var name = entry.FullName;

                    // ZIP entry.Name is the basename; valid full-state
                    // archives intentionally contain AppData/ subpaths.
                    // Validate the complete relative name instead of
                    // incorrectly rejecting all nested cache files.
                    if (!FullStateBackup.IsAllowedArchiveEntry(name) ||
                        !names.Add(name))
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains unsafe or duplicate file names");
                    }

                    expandedBytes += entry.Length;
                }
            }
            catch (InvalidDataException)
            {
                throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive is not a valid ZIP file");
            }
        }

        private static void ValidateBackupConfig(string configFile)
        {
            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };

                using var reader = XmlReader.Create(configFile, settings);
                var document = XDocument.Load(reader);

                if (!string.Equals(document.Root?.Name.LocalName, "Config", StringComparison.Ordinal) ||
                    document.Root.Name.NamespaceName.Length != 0)
                {
                    throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive has an invalid configuration root");
                }

                // Existing configuration providers convert these known values
                // during startup. Well-formed XML with invalid types can
                // otherwise prevent the restored application from starting.
                var numericSettings = new[]
                {
                    "Port",
                    "SslPort",
                    "PostgresPort",
                    "SyslogPort",
                    "LogRotate",
                    "LogSizeLimit"
                };

                foreach (var setting in numericSettings)
                {
                    var values = document.Root.Descendants(setting).ToList();

                    if (values.Count > 1)
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains duplicate configuration setting: " + setting);
                    }

                    if (values.Count == 1 &&
                        (!int.TryParse(values[0].Value, out var value) ||
                         (setting == "Port" && (value < 1 || value > 65535))))
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains an invalid numeric configuration setting: " + setting);
                    }
                }

                var booleanSettings = new[]
                {
                    "EnableSsl",
                    "LaunchBrowser",
                    "AuthenticationEnabled",
                    "TrustCgnatIpAddresses",
                    "AnalyticsEnabled",
                    "LogDbEnabled",
                    "LogSql",
                    "FilterSentryEvents",
                    "ProfilerEnabled",
                    "UpdateAutomatically"
                };

                foreach (var setting in booleanSettings)
                {
                    var values = document.Root.Descendants(setting).ToList();

                    if (values.Count > 1 ||
                        (values.Count == 1 && !bool.TryParse(values[0].Value, out _)))
                    {
                        throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains an invalid Boolean configuration setting: " + setting);
                    }
                }
            }
            catch (XmlException)
            {
                throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains malformed configuration XML");
            }
            catch (IOException)
            {
                throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains unreadable configuration XML");
            }
        }

        private static void ValidateBackupDatabase(string databaseFile)
        {
            try
            {
                var connectionString = new SQLiteConnectionStringBuilder
                {
                    DataSource = databaseFile,
                    ReadOnly = true,
                    FailIfMissing = true,
                    Pooling = false,
                    Version = 3
                }.ConnectionString;

                using var connection = new SQLiteConnection(connectionString);
                connection.Open();

                using var quickCheck = new SQLiteCommand("PRAGMA quick_check;", connection);

                if (!string.Equals(quickCheck.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
                {
                    throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains an invalid SQLite database");
                }

                // Older Media Vision-format backups also contain these two tables.
                // An unrelated SQLite database must not replace live data.
                using var schemaCheck = new SQLiteCommand(
                    "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('VersionInfo', 'Series');",
                    connection);

                if (Convert.ToInt32(schemaCheck.ExecuteScalar()) != 2)
                {
                    throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive is not a Media Vision database");
                }
            }
            catch (SQLiteException)
            {
                throw new RestoreBackupFailedException(HttpStatusCode.BadRequest, "Backup archive contains an invalid SQLite database");
            }
        }

        public string GetBackupFolder()
        {
            var backupFolder = _configService.BackupFolder;

            if (Path.IsPathRooted(backupFolder))
            {
                return backupFolder;
            }

            return Path.Combine(_appFolderInfo.GetAppDataPath(), backupFolder);
        }

        public string GetBackupFolder(BackupType backupType)
        {
            return Path.Combine(GetBackupFolder(), backupType.ToString().ToLower());
        }

        private void Cleanup()
        {
            if (_diskProvider.FolderExists(_backupTempFolder))
            {
                _diskProvider.EmptyFolder(_backupTempFolder);
            }
        }

        private void BackupDatabase()
        {
            if (_maindDb.DatabaseType == DatabaseType.SQLite)
            {
                _logger.ProgressDebug("Backing up database");

                _makeDatabaseBackup.BackupDatabase(_maindDb, _backupTempFolder);
            }
        }

        private void BackupConfigFile()
        {
            _logger.ProgressDebug("Backing up config.xml");

            var configFile = _appFolderInfo.GetConfigPath();
            var tempConfigFile = Path.Combine(_backupTempFolder, Path.GetFileName(configFile));

            _diskTransferService.TransferFile(configFile, tempConfigFile, TransferMode.Copy);
        }

        private void CreateVersionInfo(DateTime dateNow)
        {
            var tempFile = Path.Combine(_backupTempFolder, "INFO");

            var builder = new StringBuilder();
            builder.AppendLine($"v{BuildInfo.Version}");
            builder.AppendLine($"{dateNow:yyyy-MM-dd HH:mm:ss}");

            _diskProvider.WriteAllText(tempFile, builder.ToString());
        }

        private void CleanupOldBackups(BackupType backupType)
        {
            var retention = _configService.BackupRetention;

            _logger.Debug("Cleaning up backup files older than {0} days", retention);
            var files = GetBackupFiles(GetBackupFolder(backupType));

            foreach (var file in files)
            {
                var lastWriteTime = _diskProvider.FileGetLastWrite(file);

                if (lastWriteTime.AddDays(retention) < DateTime.UtcNow)
                {
                    _logger.Debug("Deleting old backup file: {0}", file);
                    _diskProvider.DeleteFile(file);
                }
            }

            _logger.Debug("Finished cleaning up old backup files");
        }

        private IEnumerable<string> GetBackupFiles(string path)
        {
            var files = _diskProvider.GetFiles(path, false);

            return files.Where(f => BackupFileRegex.IsMatch(f));
        }

        public void Execute(BackupCommand message)
        {
            var fullState = message.Type != BackupType.Manual;
            Backup(message.Type,
                fullState || message.IncludeMediaCover,
                fullState || message.IncludeCustomState);
        }
    }
}
