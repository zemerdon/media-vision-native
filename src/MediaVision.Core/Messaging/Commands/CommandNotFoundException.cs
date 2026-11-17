using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Messaging.Commands
{
    public class CommandNotFoundException : MediaVisionException
    {
        public CommandNotFoundException(string contract)
            : base("Couldn't find command " + contract)
        {
        }
    }
}
