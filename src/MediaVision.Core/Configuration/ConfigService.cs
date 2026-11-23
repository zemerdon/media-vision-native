using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaVision.Common.EnsureThat;
using MediaVision.Common.Http.Proxy;
using MediaVision.Core.Configuration.Events;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Languages;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.EpisodeImport;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Qualities;
using MediaVision.Core.Security;
using NLog;

namespace MediaVision.Core.Configuration
{
    public enum ConfigKey
    {
        DownloadedEpisodesFolder
    }

    public class ConfigService : IConfigService
    {
        private readonly IConfigRepository _repository;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;
        private static Dictionary<string, string> _cache;

        public ConfigService(IConfigRepository repository, IEventAggregator eventAggregator, Logger logger)
        {
            _repository = repository;
            _eventAggregator = eventAggregator;
            _logger = logger;
            _cache = new Dictionary<string, string>();
        }

        private Dictionary<string, object> AllWithDefaults()
        {
            var dict = new Dictionary<string, object>(StringComparer.InvariantCultureIgnoreCase);

            var type = GetType();
            var properties = type.GetProperties();

            foreach (var propertyInfo in properties)
            {
                var value = propertyInfo.GetValue(this, null);
                dict.Add(propertyInfo.Name, value);
            }

            return dict;
        }

        public void SaveConfigDictionary(Dictionary<string, object> configValues)
        {
            var allWithDefaults = AllWithDefaults();
            var hasUpdated = false;

            foreach (var configValue in configValues)
            {
                allWithDefaults.TryGetValue(configValue.Key, out var currentValue);
                if (currentValue == null || configValue.Value == null)
                {
                    continue;
                }

                var equal = configValue.Value.ToString().Equals(currentValue.ToString());

                if (!equal)
                {
                    hasUpdated = true;
                    SetValue(configValue.Key, configValue.Value.ToString());
                }
            }

            if (hasUpdated)
            {
                _eventAggregator.PublishEvent(new ConfigSavedEvent());
            }
        }

        public bool IsDefined(string key)
        {
            // Use the same normalized cache as GetValue. A migrated config
            // value can be present as PascalCase in SQLite and still have
            // an explicit, valid value (e.g. Completed Download Handling).
            EnsureCache();
            return _cache.ContainsKey(key.ToLowerInvariant());
        }

        public bool AutoUnmonitorPreviouslyDownloadedEpisodes
        {
            get { return GetValueBoolean("AutoUnmonitorPreviouslyDownloadedEpisodes"); }
            set { SetValue("AutoUnmonitorPreviouslyDownloadedEpisodes", value); }
        }

        public int Retention
        {
            get { return GetValueInt("Retention", 0); }
            set { SetValue("Retention", value); }
        }

        public string RecycleBin
        {
            get { return GetValue("RecycleBin", string.Empty); }
            set { SetValue("RecycleBin", value); }
        }

        public int RecycleBinCleanupDays
        {
            get { return GetValueInt("RecycleBinCleanupDays", 7); }
            set { SetValue("RecycleBinCleanupDays", value); }
        }

        public int RssSyncInterval
        {
            get { return GetValueInt("RssSyncInterval", 15); }

            set { SetValue("RssSyncInterval", value); }
        }

        public bool AutoRssGapRecovery
        {
            get { return GetValueBoolean("AutoRssGapRecovery", false); }
            set { SetValue("AutoRssGapRecovery", value); }
        }

        public int RssGapRecoveryMaxSearches
        {
            get { return GetValueInt("RssGapRecoveryMaxSearches", 5); }
            set { SetValue("RssGapRecoveryMaxSearches", value); }
        }

        public int RssGapRecoveryCooldownMinutes
        {
            get { return GetValueInt("RssGapRecoveryCooldownMinutes", 180); }
            set { SetValue("RssGapRecoveryCooldownMinutes", value); }
        }

        public bool RssGapRecoveryAutoGrab
        {
            get { return GetValueBoolean("RssGapRecoveryAutoGrab", false); }
            set { SetValue("RssGapRecoveryAutoGrab", value); }
        }

        public int MaximumSize
        {
            get { return GetValueInt("MaximumSize", 0); }
            set { SetValue("MaximumSize", value); }
        }

        public int MinimumAge
        {
            get { return GetValueInt("MinimumAge", 0); }

            set { SetValue("MinimumAge", value); }
        }

        public ProperDownloadTypes DownloadPropersAndRepacks
        {
            get { return GetValueEnum("DownloadPropersAndRepacks", ProperDownloadTypes.PreferAndUpgrade); }

            set { SetValue("DownloadPropersAndRepacks", value); }
        }

        public bool EnableCompletedDownloadHandling
        {
            get { return GetValueBoolean("EnableCompletedDownloadHandling", true); }

            set { SetValue("EnableCompletedDownloadHandling", value); }
        }

        public bool AutoRedownloadFailed
        {
            get { return GetValueBoolean("AutoRedownloadFailed", true); }

            set { SetValue("AutoRedownloadFailed", value); }
        }

        public bool AutoRedownloadFailedFromInteractiveSearch
        {
            get { return GetValueBoolean("AutoRedownloadFailedFromInteractiveSearch", true); }

            set { SetValue("AutoRedownloadFailedFromInteractiveSearch", value); }
        }

        public bool CreateEmptySeriesFolders
        {
            get { return GetValueBoolean("CreateEmptySeriesFolders", false); }

            set { SetValue("CreateEmptySeriesFolders", value); }
        }

        public bool DeleteEmptyFolders
        {
            get { return GetValueBoolean("DeleteEmptyFolders", false); }

            set { SetValue("DeleteEmptyFolders", value); }
        }

        public FileDateType FileDate
        {
            get { return GetValueEnum("FileDate", FileDateType.None); }

            set { SetValue("FileDate", value); }
        }

        public string DownloadClientWorkingFolders
        {
            get { return GetValue("DownloadClientWorkingFolders", "_UNPACK_|_FAILED_"); }
            set { SetValue("DownloadClientWorkingFolders", value); }
        }

        public int DownloadClientHistoryLimit
        {
            get { return GetValueInt("DownloadClientHistoryLimit", 60); }

            set { SetValue("DownloadClientHistoryLimit", value); }
        }

        public bool SkipFreeSpaceCheckWhenGrabbing
        {
            get { return GetValueBoolean("SkipFreeSpaceCheckWhenGrabbing", false); }

            set { SetValue("SkipFreeSpaceCheckWhenGrabbing", value); }
        }

        public bool SkipFreeSpaceCheckWhenImporting
        {
            get { return GetValueBoolean("SkipFreeSpaceCheckWhenImporting", false); }

            set { SetValue("SkipFreeSpaceCheckWhenImporting", value); }
        }

        public int MinimumFreeSpaceWhenImporting
        {
            get { return GetValueInt("MinimumFreeSpaceWhenImporting", 100); }

            set { SetValue("MinimumFreeSpaceWhenImporting", value); }
        }

        public bool CopyUsingHardlinks
        {
            get { return GetValueBoolean("CopyUsingHardlinks", true); }

            set { SetValue("CopyUsingHardlinks", value); }
        }

        public bool EnableMediaInfo
        {
            get { return GetValueBoolean("EnableMediaInfo", true); }

            set { SetValue("EnableMediaInfo", value); }
        }

        public bool UseScriptImport
        {
            get { return GetValueBoolean("UseScriptImport", false); }

            set { SetValue("UseScriptImport", value); }
        }

        public string ScriptImportPath
        {
            get { return GetValue("ScriptImportPath"); }

            set { SetValue("ScriptImportPath", value); }
        }

        public bool ImportExtraFiles
        {
            get { return GetValueBoolean("ImportExtraFiles", false); }

            set { SetValue("ImportExtraFiles", value); }
        }

        public string ExtraFileExtensions
        {
            get { return GetValue("ExtraFileExtensions", "srt"); }

            set { SetValue("ExtraFileExtensions", value); }
        }

        public RescanAfterRefreshType RescanAfterRefresh
        {
            get { return GetValueEnum("RescanAfterRefresh", RescanAfterRefreshType.Always); }

            set { SetValue("RescanAfterRefresh", value); }
        }

        public EpisodeTitleRequiredType EpisodeTitleRequired
        {
            get { return GetValueEnum("EpisodeTitleRequired", EpisodeTitleRequiredType.Always); }

            set { SetValue("EpisodeTitleRequired", value); }
        }

        public string UserRejectedExtensions
        {
            get { return GetValue("UserRejectedExtensions", string.Empty); }
            set { SetValue("UserRejectedExtensions", value); }
        }

        public SeasonPackUpgradeType SeasonPackUpgrade
        {
            get { return GetValueEnum("SeasonPackUpgrade", SeasonPackUpgradeType.All); }
            set { SetValue("SeasonPackUpgrade", value); }
        }

        public double SeasonPackUpgradeThreshold
        {
            get { return GetValueDouble("SeasonPackUpgradeThreshold", 100.0); }
            set { SetValue("SeasonPackUpgradeThreshold", value); }
        }

        public bool SetPermissionsLinux
        {
            get { return GetValueBoolean("SetPermissionsLinux", false); }

            set { SetValue("SetPermissionsLinux", value); }
        }

        public string ChmodFolder
        {
            get { return GetValue("ChmodFolder", "755"); }

            set { SetValue("ChmodFolder", value); }
        }

        public string ChownGroup
        {
            get { return GetValue("ChownGroup", ""); }

            set { SetValue("ChownGroup", value); }
        }

        public ListSyncLevelType ListSyncLevel
        {
            get { return GetValueEnum("ListSyncLevel", ListSyncLevelType.Disabled); }
            set { SetValue("ListSyncLevel", value); }
        }

        public int ListSyncTag
        {
            get { return GetValueInt("ListSyncTag"); }
            set { SetValue("ListSyncTag", value); }
        }

        public string ShortDateFormat
        {
            get { return GetValue("ShortDateFormat", "MMM D YYYY"); }

            set { SetValue("ShortDateFormat", value); }
        }

        public string LongDateFormat
        {
            get { return GetValue("LongDateFormat", "dddd, MMMM D YYYY"); }

            set { SetValue("LongDateFormat", value); }
        }

        public string TimeFormat
        {
            get { return GetValue("TimeFormat", "h(:mm)a"); }

            set { SetValue("TimeFormat", value); }
        }

        public string TimeZone
        {
            get { return GetValue("TimeZone", ""); }

            set { SetValue("TimeZone", value); }
        }

        public bool ShowRelativeDates
        {
            get { return GetValueBoolean("ShowRelativeDates", true); }

            set { SetValue("ShowRelativeDates", value); }
        }

        public bool EnableColorImpairedMode
        {
            get { return GetValueBoolean("EnableColorImpairedMode", false); }

            set { SetValue("EnableColorImpairedMode", value); }
        }

        public int UILanguage
        {
            get { return GetValueInt("UILanguage", (int)Language.English); }

            set { SetValue("UILanguage", value); }
        }

        // Presentation-only, shared by Series and Movies. These settings
        // never change either manager's operational configuration.
        public string LayoutDensity
        {
            get { return GetValue("LayoutDensity", "comfortable"); }
            set { SetValue("LayoutDensity", value); }
        }

        public string UiFontSize
        {
            get { return GetValue("UiFontSize", "normal"); }
            set { SetValue("UiFontSize", value); }
        }

        public string SidebarSpacing
        {
            get { return GetValue("SidebarSpacing", "normal"); }
            set { SetValue("SidebarSpacing", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarSeriesHeadingFont
        {
            get { return GetValue("SidebarSeriesHeadingFont", "inherit"); }
            set { SetValue("SidebarSeriesHeadingFont", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarSeriesHeadingColor
        {
            get { return GetValue("SidebarSeriesHeadingColor", "#c9dff7"); }
            set { SetValue("SidebarSeriesHeadingColor", value); }
        }

        public string SidebarSeriesHeadingSize
        {
            get { return GetValue("SidebarSeriesHeadingSize", "inherit"); }
            set { SetValue("SidebarSeriesHeadingSize", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarMoviesHeadingFont
        {
            get { return GetValue("SidebarMoviesHeadingFont", "inherit"); }
            set { SetValue("SidebarMoviesHeadingFont", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarMoviesHeadingColor
        {
            get { return GetValue("SidebarMoviesHeadingColor", "#c9dff7"); }
            set { SetValue("SidebarMoviesHeadingColor", value); }
        }

        public string SidebarMoviesHeadingSize
        {
            get { return GetValue("SidebarMoviesHeadingSize", "inherit"); }
            set { SetValue("SidebarMoviesHeadingSize", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarSystemHeadingFont
        {
            get { return GetValue("SidebarSystemHeadingFont", "inherit"); }
            set { SetValue("SidebarSystemHeadingFont", value); }
        }

        // Sidebar heading presentation only, shared UI; never used by a manager.
        public string SidebarSystemHeadingColor
        {
            get { return GetValue("SidebarSystemHeadingColor", "#c9dff7"); }
            set { SetValue("SidebarSystemHeadingColor", value); }
        }

        public string SidebarSystemHeadingSize
        {
            get { return GetValue("SidebarSystemHeadingSize", "inherit"); }
            set { SetValue("SidebarSystemHeadingSize", value); }
        }

        // Shared UI font scale only; never a fallback for manager operations.
        public string SidebarSeriesSubmenuSize
        {
            get { return GetValue("SidebarSeriesSubmenuSize", "inherit"); }
            set { SetValue("SidebarSeriesSubmenuSize", value); }
        }

        // Shared UI font scale only; never a fallback for manager operations.
        public string SidebarMoviesSubmenuSize
        {
            get { return GetValue("SidebarMoviesSubmenuSize", "inherit"); }
            set { SetValue("SidebarMoviesSubmenuSize", value); }
        }

        // Shared UI font scale only; never a fallback for manager operations.
        public string SidebarMvApiSubmenuSize
        {
            get { return GetValue("SidebarMvApiSubmenuSize", "inherit"); }
            set { SetValue("SidebarMvApiSubmenuSize", value); }
        }

        // Shared UI font scale only; never a fallback for manager operations.
        public string SidebarSystemSubmenuSize
        {
            get { return GetValue("SidebarSystemSubmenuSize", "inherit"); }
            set { SetValue("SidebarSystemSubmenuSize", value); }
        }

        public string SidebarMvApiHeadingFont
        {
            get { return GetValue("SidebarMvApiHeadingFont", "inherit"); }
            set { SetValue("SidebarMvApiHeadingFont", value); }
        }

        public string SidebarMvApiHeadingColor
        {
            get { return GetValue("SidebarMvApiHeadingColor", "#c9dff7"); }
            set { SetValue("SidebarMvApiHeadingColor", value); }
        }

        public string SidebarMvApiHeadingSize
        {
            get { return GetValue("SidebarMvApiHeadingSize", "inherit"); }
            set { SetValue("SidebarMvApiHeadingSize", value); }
        }

        public bool ReduceMotion
        {
            get { return GetValueBoolean("ReduceMotion", false); }
            set { SetValue("ReduceMotion", value); }
        }

        public bool ShowTableBorders
        {
            get { return GetValueBoolean("ShowTableBorders", true); }
            set { SetValue("ShowTableBorders", value); }
        }

        public string CustomAppName
        {
            get { return GetValue("CustomAppName", string.Empty); }
            set { SetValue("CustomAppName", value); }
        }

        public string CustomAppWordColors
        {
            get { return GetValue("CustomAppWordColors", "#e7f4ff,#64d1ff"); }
            set { SetValue("CustomAppWordColors", value); }
        }

        public string CustomAppNameFontSize
        {
            get { return GetValue("CustomAppNameFontSize", "18"); }
            set { SetValue("CustomAppNameFontSize", value); }
        }

        public string HeaderPowerIconStyle
        {
            get { return GetValue("HeaderPowerIconStyle", "neonGreen"); }
            set { SetValue("HeaderPowerIconStyle", value); }
        }

        // Presentation-only per-property pixel overrides (-1 uses CSS presets).
        // These NEVER touch Series or Movies operational settings.
        public int TableCellPadding
        {
            get { return GetValueInt("TableCellPadding", -1); }
            set { SetValue("TableCellPadding", value); }
        }

        public int PageBodyPadding
        {
            get { return GetValueInt("PageBodyPadding", -1); }
            set { SetValue("PageBodyPadding", value); }
        }

        public int MobilePagePadding
        {
            get { return GetValueInt("MobilePagePadding", -1); }
            set { SetValue("MobilePagePadding", value); }
        }

        public int ControlHorizontalPadding
        {
            get { return GetValueInt("ControlHorizontalPadding", -1); }
            set { SetValue("ControlHorizontalPadding", value); }
        }

        public int ToolbarHorizontalPadding
        {
            get { return GetValueInt("ToolbarHorizontalPadding", -1); }
            set { SetValue("ToolbarHorizontalPadding", value); }
        }

        public int FooterPadding
        {
            get { return GetValueInt("FooterPadding", -1); }
            set { SetValue("FooterPadding", value); }
        }

        public int FormRowSpacing
        {
            get { return GetValueInt("FormRowSpacing", -1); }
            set { SetValue("FormRowSpacing", value); }
        }

        public int PosterGridGap
        {
            get { return GetValueInt("PosterGridGap", -1); }
            set { SetValue("PosterGridGap", value); }
        }

        public int SidebarLinkVerticalPadding
        {
            get { return GetValueInt("SidebarLinkVerticalPadding", -1); }
            set { SetValue("SidebarLinkVerticalPadding", value); }
        }

        public int SidebarChildVerticalPadding
        {
            get { return GetValueInt("SidebarChildVerticalPadding", -1); }
            set { SetValue("SidebarChildVerticalPadding", value); }
        }

        public int SidebarGrandchildVerticalPadding
        {
            get { return GetValueInt("SidebarGrandchildVerticalPadding", -1); }
            set { SetValue("SidebarGrandchildVerticalPadding", value); }
        }

        public int OptimizationActivityRows
        {
            get { return GetValueInt("OptimizationActivityRows", 20); }
            set { SetValue("OptimizationActivityRows", value); }
        }

        public int OptimizationActivityHeight
        {
            get { return GetValueInt("OptimizationActivityHeight", 340); }
            set { SetValue("OptimizationActivityHeight", value); }
        }

        public int MvApiActivityRows
        {
            get { return GetValueInt("MvApiActivityRows", 250); }
            set { SetValue("MvApiActivityRows", value); }
        }

        public int MvApiActivityHeight
        {
            get { return GetValueInt("MvApiActivityHeight", 340); }
            set { SetValue("MvApiActivityHeight", value); }
        }

        public bool CleanupMetadataImages
        {
            get { return GetValueBoolean("CleanupMetadataImages", true); }

            set { SetValue("CleanupMetadataImages", value); }
        }

        public string PlexClientIdentifier => GetValue("PlexClientIdentifier", Guid.NewGuid().ToString(), true);

        public string RijndaelPassphrase => GetValue("RijndaelPassphrase", Guid.NewGuid().ToString(), true);

        public string HmacPassphrase => GetValue("HmacPassphrase", Guid.NewGuid().ToString(), true);

        public string RijndaelSalt => GetValue("RijndaelSalt", Guid.NewGuid().ToString(), true);

        public string HmacSalt => GetValue("HmacSalt", Guid.NewGuid().ToString(), true);

        public bool ProxyEnabled => GetValueBoolean("ProxyEnabled", false);

        public ProxyType ProxyType => GetValueEnum<ProxyType>("ProxyType", ProxyType.Http);

        public string ProxyHostname => GetValue("ProxyHostname", string.Empty);

        public int ProxyPort => GetValueInt("ProxyPort", 8080);

        public string ProxyUsername => GetValue("ProxyUsername", string.Empty);

        public string ProxyPassword => GetValue("ProxyPassword", string.Empty);

        public string ProxyBypassFilter => GetValue("ProxyBypassFilter", string.Empty);

        public bool ProxyBypassLocalAddresses => GetValueBoolean("ProxyBypassLocalAddresses", true);

        public string BackupFolder => GetValue("BackupFolder", "Backups");

        public int BackupInterval => GetValueInt("BackupInterval", 7);

        public int BackupRetention => GetValueInt("BackupRetention", 28);

        public CertificateValidationType CertificateValidation =>
            GetValueEnum("CertificateValidation", CertificateValidationType.Enabled);

        public string ApplicationUrl => GetValue("ApplicationUrl", string.Empty);

        // Standalone administration connection. Never a provider fallback.
        public string MvApiAdminUrl
        {
            get { return GetValue("MvApiAdminUrl", string.Empty); }
            set { SetValue("MvApiAdminUrl", value); }
        }

        public bool TrustCgnatIpAddresses
        {
            get { return GetValueBoolean("TrustCgnatIpAddresses", false); }
            set { SetValue("TrustCgnatIpAddresses", value); }
        }

        private string GetValue(string key)
        {
            return GetValue(key, string.Empty);
        }

        private bool GetValueBoolean(string key, bool defaultValue = false)
        {
            return Convert.ToBoolean(GetValue(key, defaultValue));
        }

        private int GetValueInt(string key, int defaultValue = 0)
        {
            return Convert.ToInt32(GetValue(key, defaultValue));
        }

        private double GetValueDouble(string key, double defaultValue = 0)
        {
            return Convert.ToDouble(GetValue(key, defaultValue), CultureInfo.InvariantCulture);
        }

        private T GetValueEnum<T>(string key, T defaultValue)
        {
            return (T)Enum.Parse(typeof(T), GetValue(key, defaultValue), true);
        }

        public string GetValue(string key, object defaultValue, bool persist = false)
        {
            key = key.ToLowerInvariant();
            Ensure.That(key, () => key).IsNotNullOrWhiteSpace();

            EnsureCache();

            if (_cache.TryGetValue(key, out var dbValue) && dbValue != null && !string.IsNullOrEmpty(dbValue))
            {
                return dbValue;
            }

            _logger.Trace("Using default config value for '{0}' defaultValue:'{1}'", key, defaultValue);

            if (persist)
            {
                SetValue(key, defaultValue.ToString());
            }

            return defaultValue.ToString();
        }

        private void SetValue(string key, bool value)
        {
            SetValue(key, value.ToString());
        }

        private void SetValue(string key, int value)
        {
            SetValue(key, value.ToString());
        }

        private void SetValue(string key, double value)
        {
            SetValue(key, value.ToString(CultureInfo.InvariantCulture));
        }

        private void SetValue(string key, Enum value)
        {
            SetValue(key, value.ToString().ToLower());
        }

        private void SetValue(string key, string value)
        {
            key = key.ToLowerInvariant();

            _logger.Trace("Writing Setting to database. Key:'{0}' Value:'{1}'", key, value);
            _repository.Upsert(key, value);

            ClearCache();
        }

        private void EnsureCache()
        {
            lock (_cache)
            {
                if (!_cache.Any())
                {
                    var all = _repository.All();
                    _cache = all.ToDictionary(c => c.Key.ToLower(), c => c.Value);
                }
            }
        }

        private static void ClearCache()
        {
            lock (_cache)
            {
                _cache = new Dictionary<string, string>();
            }
        }
    }
}
