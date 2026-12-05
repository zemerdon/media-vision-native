using System.Collections.Generic;

namespace MediaVision.Core.Backup
{
    public enum NativeBackupSourceType
    {
        Unknown = 0,
        Sonarr = 1,
        Radarr = 2,
        MediaVision = 3
    }

    public enum NativeBackupTargetManager
    {
        None = 0,
        Series = 1,
        Movies = 2
    }

    // Import settings are intentionally opt-in for externally sourced databases.
    public class NativeBackupImportOptions
    {
        public bool IncludeProviders { get; set; }
        public bool IncludeConfiguration { get; set; }
        public bool IncludeTags { get; set; }

        // Non-destructive selective settings import. Never run the
        // full-library replacement pipeline for these sections.
        public bool SelectOverviewFilters { get; set; }
        public bool SelectReleaseProfiles { get; set; }
        public bool SelectTagDefinitions { get; set; }
        public bool SelectDelayProfiles { get; set; }
        public bool IsSelectiveImport =>
            SelectOverviewFilters || SelectReleaseProfiles ||
            SelectTagDefinitions || SelectDelayProfiles;

        // Destructive, manager-scoped replacement; never a row-by-row merge.
        public bool OverwriteTarget { get; set; }
    }

    public class NativeBackupImportSection
    {
        public string Name { get; set; }
        public int SourceCount { get; set; }
        public bool Supported { get; set; }
        public string Note { get; set; }
    }

    public class NativeBackupRootPathMapping
    {
        public int RootFolderId { get; set; }
        public string SourcePath { get; set; }
        public string TargetPath { get; set; }
        public bool TargetPathExists { get; set; }
    }

    // Identifiers are advisory: an import copies the source mapping unchanged.
    // Titles and bounded review records never include full media paths.
    public class NativeBackupIdentityReviewItem
    {
        public string Title { get; set; }
        public string ImdbId { get; set; }
        public int ProviderId { get; set; }
        public string Reason { get; set; }
    }

    // Diagnostic only: never changes the source TMDb ID or file paths.
    public sealed class NativeBackupFolderYearWarning
    {
        public string Title { get; set; }
        public int ProviderId { get; set; }
        public int FolderYear { get; set; }
        public int MetadataYear { get; set; }
    }

    public class NativeBackupIdentitySummary
    {
        public int Total { get; set; }
        public int ImdbPresent { get; set; }
        public int ImdbMissing { get; set; }
        public int ImdbInvalid { get; set; }
        public int DuplicateImdb { get; set; }
        public int DuplicateProvider { get; set; }
        public int FolderYearConflict { get; set; }
        public List<NativeBackupFolderYearWarning> FolderYearWarnings { get; set; } = new();
        public int ReviewCount { get; set; }
        public List<NativeBackupIdentityReviewItem> ReviewItems { get; set; } = new();
    }

    public class NativeBackupImportPreview
    {
        public NativeBackupSourceType Source { get; set; }
        public NativeBackupTargetManager Target { get; set; }
        public string SourceVersion { get; set; }
        public int SourceMigrationVersion { get; set; }
        public bool SourceDatabaseHealthy { get; set; }
        public bool CanImport { get; set; }
        public int SkippedItems { get; set; }
        public bool OverwriteTarget { get; set; }
        public int ExistingTargetRecords { get; set; }
        public NativeBackupIdentitySummary IdentitySummary { get; set; } = new();
        public List<NativeBackupImportSection> Sections { get; set; } = new();
        public List<NativeBackupRootPathMapping> RootFolders { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> BlockingReasons { get; set; } = new();
    }

    public class NativeBackupImportResult
    {
        public NativeBackupSourceType Source { get; set; }
        public NativeBackupTargetManager Target { get; set; }
        public bool RestartRequired { get; set; }
        public int ImportedItems { get; set; }
        public int SkippedItems { get; set; }
        public List<string> Warnings { get; set; } = new();
    }
}
