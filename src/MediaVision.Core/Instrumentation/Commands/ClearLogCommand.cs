using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Instrumentation.Commands
{
    public class ClearLogCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
