using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Notifiarr
{
    public class NotifiarrException : MediaVisionException
    {
        public NotifiarrException(string message)
            : base(message)
        {
        }

        public NotifiarrException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
