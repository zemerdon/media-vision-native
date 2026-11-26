using System.Collections.Generic;
using MediaVision.Common.Http.Proxy;
using MediaVision.Core.ImportLists;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.EpisodeImport;
using MediaVision.Core.Qualities;
using MediaVision.Core.Security;

namespace MediaVision.Core.Configuration
{
    public interface IConfigService
    {
        void SaveConfigDictionary(Dictionary<string, object> configValues);

        bool IsDefined(string key);

        // Download Client
        string DownloadClientWorkingFolders { get; set; }
        int DownloadClientHistoryLimit { get; set; }

        // Completed/Failed Download Handling (Download client)
        bool EnableCompletedDownloadHandling { get; set; }
        bool AutoRedownloadFailed { get; set; }
        bool AutoRedownloadFailedFromInteractiveSearch { get; set; }

        // Media Management
        bool AutoUnmonitorPreviouslyDownloadedEpisodes { get; set; }
        string RecycleBin { get; set; }
        int RecycleBinCleanupDays { get; set; }
        ProperDownloadTypes DownloadPropersAndRepacks { get; set; }
        bool CreateEmptySeriesFolders { get; set; }
        bool DeleteEmptyFolders { get; set; }
        FileDateType FileDate { get; set; }
        bool SkipFreeSpaceCheckWhenGrabbing { get; set; }
        bool SkipFreeSpaceCheckWhenImporting { get; set; }
        int MinimumFreeSpaceWhenImporting { get; set; }
        bool CopyUsingHardlinks { get; set; }
        bool EnableMediaInfo { get; set; }
        bool UseScriptImport { get; set; }
        string ScriptImportPath { get; set; }
        bool ImportExtraFiles { get; set; }
        string ExtraFileExtensions { get; set; }
        RescanAfterRefreshType RescanAfterRefresh { get; set; }
        EpisodeTitleRequiredType EpisodeTitleRequired { get; set; }
        string UserRejectedExtensions { get; set; }

        // Season Pack Upgrade (Media Management)
        SeasonPackUpgradeType SeasonPackUpgrade { get; set; }
        double SeasonPackUpgradeThreshold { get; set; }

        // Permissions (Media Management)
        bool SetPermissionsLinux { get; set; }
        string ChmodFolder { get; set; }
        string ChownGroup { get; set; }

        // Indexers
        int Retention { get; set; }
        int RssSyncInterval { get; set; }
        bool AutoRssGapRecovery { get; set; }
        int RssGapRecoveryMaxSearches { get; set; }
        int RssGapRecoveryCooldownMinutes { get; set; }
        bool RssGapRecoveryAutoGrab { get; set; }
        int MaximumSize { get; set; }
        int MinimumAge { get; set; }

        ListSyncLevelType ListSyncLevel { get; set; }
        int ListSyncTag { get; set; }

        // UI
        string ShortDateFormat { get; set; }
        string LongDateFormat { get; set; }
        string TimeFormat { get; set; }
        string TimeZone { get; set; }
        bool ShowRelativeDates { get; set; }
        bool EnableColorImpairedMode { get; set; }
        int UILanguage { get; set; }
        string LayoutDensity { get; set; }
        string UiFontSize { get; set; }
        string SidebarSpacing { get; set; }
        string SidebarSeriesHeadingFont { get; set; }
        string SidebarSeriesHeadingColor { get; set; }
        string SidebarSeriesHeadingSize { get; set; }
        string SidebarMoviesHeadingFont { get; set; }
        string SidebarMoviesHeadingColor { get; set; }
        string SidebarMoviesHeadingSize { get; set; }
        string SidebarSystemHeadingFont { get; set; }
        string SidebarSystemHeadingColor { get; set; }
        string SidebarSystemHeadingSize { get; set; }
        string SidebarSeriesSubmenuSize { get; set; }
        string SidebarMoviesSubmenuSize { get; set; }
        string SidebarMvApiSubmenuSize { get; set; }
        string SidebarSystemSubmenuSize { get; set; }
        string SidebarMvApiHeadingFont { get; set; }
        string SidebarMvApiHeadingColor { get; set; }
        string SidebarMvApiHeadingSize { get; set; }

        bool ReduceMotion { get; set; }
        bool ShowTableBorders { get; set; }
        string CustomAppName { get; set; }
        string CustomAppWordColors { get; set; }
        string CustomAppNameFontSize { get; set; }
        string HeaderPowerIconStyle { get; set; }

        // -1 follows the shared density/sidebar preset; 0 is actual zero pixels.
        int TableCellPadding { get; set; }
        int PageBodyPadding { get; set; }
        int MobilePagePadding { get; set; }
        int ControlHorizontalPadding { get; set; }
        int ToolbarHorizontalPadding { get; set; }
        int FooterPadding { get; set; }
        int FormRowSpacing { get; set; }
        int PosterGridGap { get; set; }
        int SidebarLinkVerticalPadding { get; set; }
        int SidebarChildVerticalPadding { get; set; }
        int SidebarGrandchildVerticalPadding { get; set; }
        int OptimizationActivityRows { get; set; }
        int OptimizationActivityHeight { get; set; }
        int MvApiActivityRows { get; set; }
        int MvApiActivityHeight { get; set; }

        // Internal
        bool CleanupMetadataImages { get; set; }
        string PlexClientIdentifier { get; }

        // Forms Auth
        string RijndaelPassphrase { get; }
        string HmacPassphrase { get; }
        string RijndaelSalt { get; }
        string HmacSalt { get; }

        // Proxy
        bool ProxyEnabled { get; }
        ProxyType ProxyType { get; }
        string ProxyHostname { get; }
        int ProxyPort { get; }
        string ProxyUsername { get; }
        string ProxyPassword { get; }
        string ProxyBypassFilter { get; }
        bool ProxyBypassLocalAddresses { get; }

        // Backups
        string BackupFolder { get; }
        int BackupInterval { get; }
        int BackupRetention { get; }

        CertificateValidationType CertificateValidation { get; }
        string ApplicationUrl { get; }
        string MvApiAdminUrl { get; set; }
    }
}
