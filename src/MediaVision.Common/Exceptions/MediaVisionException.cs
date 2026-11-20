using System;

namespace MediaVision.Common.Exceptions
{
    public abstract class MediaVisionException : ApplicationException
    {
        protected MediaVisionException(string message, params object[] args)
            : base(string.Format(message, args))
        {
        }

        protected MediaVisionException(string message)
            : base(message)
        {
        }

        protected MediaVisionException(string message, Exception innerException, params object[] args)
            : base(string.Format(message, args), innerException)
        {
        }

        protected MediaVisionException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
