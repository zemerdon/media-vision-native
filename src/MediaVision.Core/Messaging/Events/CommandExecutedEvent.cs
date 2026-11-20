using MediaVision.Common.Messaging;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Messaging.Events
{
    public class CommandExecutedEvent : IEvent
    {
        public CommandModel Command { get; private set; }

        public CommandExecutedEvent(CommandModel command)
        {
            Command = command;
        }
    }
}
