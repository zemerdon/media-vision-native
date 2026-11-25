using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Backup
{
    public class BackupCommand : Command
    {
        // These are presentation-specified manual-backup choices only.
        // Scheduled and updater recovery backups always include all state.
        public bool IncludeMediaCover { get; set; } = true;
        public bool IncludeCustomState { get; set; } = true;

        public BackupType Type
        {
            get
            {
                if (Trigger == CommandTrigger.Scheduled)
                {
                    return BackupType.Scheduled;
                }

                return BackupType.Manual;
            }
        }

        public override bool SendUpdatesToClient => true;

        public override bool UpdateScheduledTask => Type == BackupType.Scheduled;
    }

    public enum BackupType
    {
        Scheduled = 0,
        Manual = 1,
        Update = 2
    }
}
