using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Update.Commands
{
    public class ApplicationUpdateCommand : Command
    {
        public bool InstallMajorUpdate { get; set; }

        // Null means the legacy/default safe behaviour (create a backup).
        public bool? CreateBackup { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool IsExclusive => true;
    }
}
