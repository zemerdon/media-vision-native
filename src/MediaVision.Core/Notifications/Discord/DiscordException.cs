using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Discord
{
    public class DiscordException : MediaVisionException
    {
        public DiscordException(string message)
            : base(message)
        {
        }

        public DiscordException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
