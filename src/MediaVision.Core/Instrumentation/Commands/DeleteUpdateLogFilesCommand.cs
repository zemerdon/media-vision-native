using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Instrumentation.Commands
{
    public class DeleteUpdateLogFilesCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
