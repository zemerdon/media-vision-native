using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Organizer
{
    public class NamingFormatException : MediaVisionException
    {
        public NamingFormatException(string message, params object[] args)
            : base(message, args)
        {
        }

        public NamingFormatException(string message)
            : base(message)
        {
        }
    }
}
