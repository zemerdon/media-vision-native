using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Webhook
{
    public class WebhookException : MediaVisionException
    {
        public WebhookException(string message)
            : base(message)
        {
        }

        public WebhookException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
