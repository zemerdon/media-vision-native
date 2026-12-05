using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Parser
{
    public class InvalidDateException : MediaVisionException
    {
        public InvalidDateException(string message, params object[] args)
            : base(message, args)
        {
        }

        public InvalidDateException(string message)
            : base(message)
        {
        }
    }
}
