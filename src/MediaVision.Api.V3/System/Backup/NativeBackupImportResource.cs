using System.Collections.Generic;

namespace MediaVision.Api.V3.System.Backup
{
    public class NativeBackupImportSectionResource
    {
        public string Name { get; set; }
        public int SourceCount { get; set; }
        public bool Supported { get; set; }
        public string Note { get; set; }
    }

    public class NativeBackupRootPathMappingResource
    {
        public int RootFolderId { get; set; }
        public string SourcePath { get; set; }
        public string TargetPath { get; set; }
        public bool TargetPathExists { get; set; }
    }

    public class NativeBackupIdentityReviewItemResource
    {
        public string Title { get; set; }
        public string ImdbId { get; set; }
        public int ProviderId { get; set; }
        public string Reason { get; set; }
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
        public int ReviewCount { get; set; }
        public List<NativeBackupIdentityReviewItemResource> ReviewItems { get; set; } = new();
    }

    public class NativeBackupImportPreviewResource
    {
        public string Source { get; set; }
        public string Target { get; set; }
        public string SourceVersion { get; set; }
        public int SourceMigrationVersion { get; set; }
        public bool SourceDatabaseHealthy { get; set; }
        public bool CanImport { get; set; }
        public int SkippedItems { get; set; }
        public NativeBackupIdentitySummaryResource IdentitySummary { get; set; } = new();
        public List<NativeBackupImportSectionResource> Sections { get; set; } = new();
        public List<NativeBackupRootPathMappingResource> RootFolders { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> BlockingReasons { get; set; } = new();
    }

    public class NativeBackupImportResultResource
    {
        public string Source { get; set; }
        public string Target { get; set; }
        public bool RestartRequired { get; set; }
        public int ImportedItems { get; set; }
        public int SkippedItems { get; set; }
        public List<string> Warnings { get; set; } = new();
    }
}
