using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Apprise
{
    public class AppriseException : MediaVisionException
    {
        public AppriseException(string message)
            : base(message)
        {
        }

        public AppriseException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
