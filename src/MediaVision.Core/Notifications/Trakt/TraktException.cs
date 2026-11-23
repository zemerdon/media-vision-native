using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Trakt
{
    public class TraktException : MediaVisionException
    {
        public TraktException(string message)
            : base(message)
        {
        }

        public TraktException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
