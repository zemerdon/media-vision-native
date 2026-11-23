using System;

namespace MediaVision.Common.Exceptions
{
    public class MediaVisionStartupException : MediaVisionException
    {
        public MediaVisionStartupException(string message, params object[] args)
            : base("Media Vision failed to start: " + string.Format(message, args))
        {
        }

        public MediaVisionStartupException(string message)
            : base("Media Vision failed to start: " + message)
        {
        }

        public MediaVisionStartupException()
            : base("Media Vision failed to start")
        {
        }

        public MediaVisionStartupException(Exception innerException, string message, params object[] args)
            : base("Media Vision failed to start: " + string.Format(message, args), innerException)
        {
        }

        public MediaVisionStartupException(Exception innerException, string message)
            : base("Media Vision failed to start: " + message, innerException)
        {
        }

        public MediaVisionStartupException(Exception innerException)
            : base("Media Vision failed to start: " + innerException.Message)
        {
        }
    }
}
