using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Slack
{
    public class SlackExeption : MediaVisionException
    {
        public SlackExeption(string message)
            : base(message)
        {
        }

        public SlackExeption(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
