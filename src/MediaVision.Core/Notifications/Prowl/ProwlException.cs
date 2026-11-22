using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Prowl
{
    public class ProwlException : MediaVisionException
    {
        public ProwlException(string message)
            : base(message)
        {
        }

        public ProwlException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
