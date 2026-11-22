using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Configuration
{
    public class ResetApiKeyCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
