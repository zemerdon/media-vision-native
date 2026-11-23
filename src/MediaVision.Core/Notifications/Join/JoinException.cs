using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Join
{
    public class JoinException : MediaVisionException
    {
        public JoinException(string message)
            : base(message)
        {
        }

        public JoinException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
