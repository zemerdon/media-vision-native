using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Synology
{
    public class SynologyException : MediaVisionException
    {
        public SynologyException(string message)
            : base(message)
        {
        }

        public SynologyException(string message, params object[] args)
            : base(message, args)
        {
        }
    }
}
