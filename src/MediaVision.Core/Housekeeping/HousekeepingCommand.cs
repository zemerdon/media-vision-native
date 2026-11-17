using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Housekeeping
{
    public class HousekeepingCommand : Command
    {
        public override bool IsExclusive => true;
    }
}
