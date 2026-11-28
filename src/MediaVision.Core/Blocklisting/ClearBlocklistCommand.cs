using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Blocklisting
{
    public class ClearBlocklistCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
