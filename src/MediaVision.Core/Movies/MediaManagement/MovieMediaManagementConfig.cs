using MediaVision.Core.Configuration;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.MediaManagement
{
    public class MovieMediaManagementConfig : ModelBase
    {
        public static MovieMediaManagementConfig Default => new()
        {
            CreateEmptyMovieFolders = false,
            DeleteEmptyFolders = false,
            AutoUnmonitorPreviouslyDownloadedMovies = false,
            EnableMediaInfo = true,
            ImportExtraFiles = false,
            ExtraFileExtensions = "srt",
            UseScriptImport = false,
            ScriptImportPath = string.Empty,
            SkipFreeSpaceCheckWhenImporting = false,
            MinimumFreeSpaceWhenImporting = 100,
            RescanAfterRefresh = RescanAfterRefreshType.Always,
            RecycleBin = string.Empty,
            RecycleBinCleanupDays = 7,
            SetPermissionsLinux = false,
            ChmodFolder = "755",
            ChownGroup = string.Empty
        };

        public bool CreateEmptyMovieFolders { get; set; }
        public bool DeleteEmptyFolders { get; set; }
        public bool AutoUnmonitorPreviouslyDownloadedMovies { get; set; }
        public bool EnableMediaInfo { get; set; }
        public bool ImportExtraFiles { get; set; }
        public string ExtraFileExtensions { get; set; }
        public bool UseScriptImport { get; set; }
        public string ScriptImportPath { get; set; }
        public bool SkipFreeSpaceCheckWhenImporting { get; set; }
        public int MinimumFreeSpaceWhenImporting { get; set; }
        public RescanAfterRefreshType RescanAfterRefresh { get; set; }
        public string RecycleBin { get; set; }
        public int RecycleBinCleanupDays { get; set; }
        public bool SetPermissionsLinux { get; set; }
        public string ChmodFolder { get; set; }
        public string ChownGroup { get; set; }
    }
}
