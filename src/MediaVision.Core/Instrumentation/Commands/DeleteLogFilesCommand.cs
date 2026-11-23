using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Instrumentation.Commands
{
    public class DeleteLogFilesCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
