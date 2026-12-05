namespace MediaVision.Api.V5.System.Backup;

public class NativeBackupImportSectionResource
{
    public required string Name { get; set; }
    public int SourceCount { get; set; }
    public bool Supported { get; set; }
    public string? Note { get; set; }
}

public class NativeBackupRootPathMappingResource
{
    public int RootFolderId { get; set; }
    public required string SourcePath { get; set; }
    public required string TargetPath { get; set; }
    public bool TargetPathExists { get; set; }
}

public class NativeBackupIdentityReviewItemResource
{
    public required string Title { get; set; }
    public string? ImdbId { get; set; }
    public int ProviderId { get; set; }
    public required string Reason { get; set; }
}

public class NativeBackupFolderYearWarningResource
{
    public required string Title { get; set; }
    public int ProviderId { get; set; }
    public int FolderYear { get; set; }
    public int MetadataYear { get; set; }
}

public class NativeBackupIdentitySummaryResource
{
    public int Total { get; set; }
    public int ImdbPresent { get; set; }
    public int ImdbMissing { get; set; }
    public int ImdbInvalid { get; set; }
    public int DuplicateImdb { get; set; }
    public int DuplicateProvider { get; set; }
    public int FolderYearConflict { get; set; }
    public List<NativeBackupFolderYearWarningResource> FolderYearWarnings { get; set; } = [];
    public int ReviewCount { get; set; }
    public List<NativeBackupIdentityReviewItemResource> ReviewItems { get; set; } = [];
}

public class NativeBackupImportPreviewResource
{
    public required string Source { get; set; }
    public required string Target { get; set; }
    public string? SourceVersion { get; set; }
    public int SourceMigrationVersion { get; set; }
    public string? SourceSha256 { get; set; }
    public bool SourceDatabaseHealthy { get; set; }
    public bool CanImport { get; set; }
    public int SkippedItems { get; set; }
    public NativeBackupIdentitySummaryResource IdentitySummary { get; set; } = new();
    public bool OverwriteTarget { get; set; }
    public int ExistingTargetRecords { get; set; }
    public List<NativeBackupImportSectionResource> Sections { get; set; } = [];
    public List<NativeBackupRootPathMappingResource> RootFolders { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public List<string> BlockingReasons { get; set; } = [];
}

public class NativeBackupImportResultResource
{
    public required string Source { get; set; }
    public required string Target { get; set; }
    public bool RestartRequired { get; set; }
    public int ImportedItems { get; set; }
    public int SkippedItems { get; set; }
    public List<string> Warnings { get; set; } = [];
}
