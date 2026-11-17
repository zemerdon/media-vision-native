using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Ntfy
{
    public class NtfyException : MediaVisionException
    {
        public NtfyException(string message)
            : base(message)
        {
        }

        public NtfyException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
