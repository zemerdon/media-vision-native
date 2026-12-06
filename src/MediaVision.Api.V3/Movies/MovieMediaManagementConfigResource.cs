using MediaVision.Core.Configuration;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieMediaManagementConfigResource : RestResource
    {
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

    public static class MovieMediaManagementConfigResourceMapper
    {
        public static MovieMediaManagementConfigResource ToResource(
            MovieMediaManagementConfig model)
        {
            return new MovieMediaManagementConfigResource
            {
                Id = model.Id,
                CreateEmptyMovieFolders = model.CreateEmptyMovieFolders,
                DeleteEmptyFolders = model.DeleteEmptyFolders,
                AutoUnmonitorPreviouslyDownloadedMovies =
                    model.AutoUnmonitorPreviouslyDownloadedMovies,
                EnableMediaInfo = model.EnableMediaInfo,
                ImportExtraFiles = model.ImportExtraFiles,
                ExtraFileExtensions = model.ExtraFileExtensions,
                UseScriptImport = model.UseScriptImport,
                ScriptImportPath = model.ScriptImportPath,
                SkipFreeSpaceCheckWhenImporting = model.SkipFreeSpaceCheckWhenImporting,
                MinimumFreeSpaceWhenImporting = model.MinimumFreeSpaceWhenImporting,
                RescanAfterRefresh = model.RescanAfterRefresh,
                RecycleBin = model.RecycleBin,
                RecycleBinCleanupDays = model.RecycleBinCleanupDays,
                SetPermissionsLinux = model.SetPermissionsLinux,
                ChmodFolder = model.ChmodFolder,
                ChownGroup = model.ChownGroup
            };
        }

        public static MovieMediaManagementConfig ToModel(
            MovieMediaManagementConfigResource resource)
        {
            return new MovieMediaManagementConfig
            {
                Id = resource.Id,
                CreateEmptyMovieFolders = resource.CreateEmptyMovieFolders,
                DeleteEmptyFolders = resource.DeleteEmptyFolders,
                AutoUnmonitorPreviouslyDownloadedMovies =
                    resource.AutoUnmonitorPreviouslyDownloadedMovies,
                EnableMediaInfo = resource.EnableMediaInfo,
                ImportExtraFiles = resource.ImportExtraFiles,
                ExtraFileExtensions = resource.ExtraFileExtensions ?? "srt",
                UseScriptImport = resource.UseScriptImport,
                ScriptImportPath = resource.ScriptImportPath ?? string.Empty,
                SkipFreeSpaceCheckWhenImporting = resource.SkipFreeSpaceCheckWhenImporting,
                MinimumFreeSpaceWhenImporting = resource.MinimumFreeSpaceWhenImporting,
                RescanAfterRefresh = resource.RescanAfterRefresh,
                RecycleBin = resource.RecycleBin ?? string.Empty,
                RecycleBinCleanupDays = resource.RecycleBinCleanupDays,
                SetPermissionsLinux = resource.SetPermissionsLinux,
                ChmodFolder = resource.ChmodFolder ?? "755",
                ChownGroup = resource.ChownGroup ?? string.Empty
            };
        }
    }
}
