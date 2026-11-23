using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Mailgun
{
    public class MailgunException : MediaVisionException
    {
        public MailgunException(string message)
            : base(message)
        {
        }

        public MailgunException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
