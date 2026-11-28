using System;
using System.Data.SQLite;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.Exceptions;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation;
using NLog;

namespace MediaVision.Common.EnvironmentInfo
{
    public interface IAppFolderFactory
    {
        void Register();
        void SetPermissions();
    }

    public class AppFolderFactory : IAppFolderFactory
    {
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public AppFolderFactory(IAppFolderInfo appFolderInfo,
                                IDiskProvider diskProvider)
        {
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
            _logger = MediaVisionLogger.GetLogger(this);
        }

        public void Register()
        {
            try
            {
                MigrateLegacyMediaVisionDatabase();
                _diskProvider.EnsureFolder(_appFolderInfo.AppDataFolder);
            }
            catch (UnauthorizedAccessException)
            {
                throw new MediaVisionStartupException("Cannot create AppFolder, Access to the path {0} is denied", _appFolderInfo.AppDataFolder);
            }

            if (OsInfo.IsWindows)
            {
                SetPermissions();
            }

            if (!_diskProvider.FolderWritable(_appFolderInfo.AppDataFolder))
            {
                throw new MediaVisionStartupException("AppFolder {0} is not writable", _appFolderInfo.AppDataFolder);
            }

            InitializeMonoApplicationData();
        }

        public void SetPermissions()
        {
            try
            {
                _diskProvider.SetEveryonePermissions(_appFolderInfo.AppDataFolder);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Couldn't set app folder permission");
            }
        }

        private void MigrateLegacyMediaVisionDatabase()
        {
            // Media Vision v1 stored its own database under a historical file name.
            // Only migrate a hybrid Media Vision schema in the selected AppData folder:
            // never import a native Sonarr/Radarr database or another manager's state.
            var databasePath = _appFolderInfo.GetDatabase();
            var previousDatabasePath = Path.Combine(_appFolderInfo.AppDataFolder, "sonarr.db");

            if (File.Exists(databasePath) || !File.Exists(previousDatabasePath))
            {
                return;
            }

            var stagingPath = databasePath + ".migration";
            try
            {
                using (var source = new SQLiteConnection(new SQLiteConnectionStringBuilder
                {
                    DataSource = previousDatabasePath,
                    ReadOnly = true,
                    FailIfMissing = true,
                    Pooling = false,
                    Version = 3
                }.ConnectionString))
                {
                    source.Open();

                    using (var schema = new SQLiteCommand(
                        "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Series', 'Movies', 'MovieRootFolders');",
                        source))
                    {
                        if (Convert.ToInt32(schema.ExecuteScalar()) != 3)
                        {
                            throw new InvalidDataException("The previous database does not contain Media Vision's independent Series and Movies schema");
                        }
                    }

                    using (var quickCheck = new SQLiteCommand("PRAGMA quick_check;", source))
                    {
                        if (!string.Equals(quickCheck.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException("The previous Media Vision database failed SQLite integrity validation");
                        }
                    }

                    if (File.Exists(stagingPath))
                    {
                        File.Delete(stagingPath);
                    }

                    using (var target = new SQLiteConnection(new SQLiteConnectionStringBuilder
                    {
                        DataSource = stagingPath,
                        Pooling = false,
                        Version = 3
                    }.ConnectionString))
                    {
                        target.Open();

                        // SQLite online backup includes committed WAL changes and
                        // creates a standalone, consistent database file.
                        source.BackupDatabase(target, "main", "main", -1, null, 0);
                    }
                }

                File.Move(stagingPath, databasePath);
                _logger.Info("Migrated Media Vision database to {0}; previous database retained for rollback", databasePath);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Media Vision database name migration failed; previous database left intact");
                throw new MediaVisionStartupException(ex, "Unable to migrate the existing Media Vision database. Restore from backup or check the data directory.");
            }
            finally
            {
                if (File.Exists(stagingPath))
                {
                    File.Delete(stagingPath);
                }
            }
        }

        private void InitializeMonoApplicationData()
        {
            if (OsInfo.IsWindows)
            {
                return;
            }

            try
            {
                // It seems that DoNotVerify is the mono behaviour even though .net docs specify a blank string
                // should be returned if the data doesn't exist.  For compatibility with .net core, explicitly
                // set DoNotVerify (which makes sense given we're explicitly checking that the folder exists)
                var configHome = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
                if (configHome.IsNullOrWhiteSpace() ||
                    configHome == "/.config" ||
                    (configHome.EndsWith("/.config") && !_diskProvider.FolderExists(configHome.GetParentPath())) ||
                    !_diskProvider.FolderExists(configHome))
                {
                    // Tell mono/netcore to use appData/.config as ApplicationData folder.
                    Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(_appFolderInfo.AppDataFolder, ".config"));
                }

                var dataHome = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
                if (dataHome.IsNullOrWhiteSpace() ||
                    dataHome == "/.local/share" ||
                    (dataHome.EndsWith("/.local/share") && !_diskProvider.FolderExists(dataHome.GetParentPath().GetParentPath())) ||
                    !_diskProvider.FolderExists(dataHome))
                {
                    // Tell mono/netcore to use appData/.config/share as LocalApplicationData folder.
                    Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(_appFolderInfo.AppDataFolder, ".config/share"));
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to initialize the mono config directory.");
            }
        }
    }
}
