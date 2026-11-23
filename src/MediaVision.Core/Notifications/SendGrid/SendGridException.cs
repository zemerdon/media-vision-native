using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.SendGrid
{
    public class SendGridException : MediaVisionException
    {
        public SendGridException(string message)
            : base(message)
        {
        }

        public SendGridException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
