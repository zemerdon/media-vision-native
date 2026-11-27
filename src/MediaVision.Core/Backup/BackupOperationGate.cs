namespace MediaVision.Core.Backup
{
    // Shared in-process guard for backup creation, restore, full/import-only
    // manager database migration and destructive managed-backup deletion.
    public static class BackupOperationGate
    {
        public static readonly object Sync = new object();
    }
}
