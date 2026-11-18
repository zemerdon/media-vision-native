using MediaVision.Common.Exceptions;

namespace MediaVision.Common.Disk
{
    public class NotParentException : MediaVisionException
    {
        public NotParentException(string message, params object[] args)
            : base(message, args)
        {
        }

        public NotParentException(string message)
            : base(message)
        {
        }
    }
}
