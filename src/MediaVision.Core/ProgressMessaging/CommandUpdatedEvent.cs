using MediaVision.Common.Messaging;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.ProgressMessaging
{
    public class CommandUpdatedEvent : IEvent
    {
        public CommandModel Command { get; set; }

        public CommandUpdatedEvent(CommandModel command)
        {
            Command = command;
        }
    }
}
