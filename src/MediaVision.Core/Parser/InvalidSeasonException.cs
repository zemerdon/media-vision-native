using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Parser
{
    public class InvalidSeasonException : MediaVisionException
    {
        public InvalidSeasonException(string message, params object[] args)
            : base(message, args)
        {
        }

        public InvalidSeasonException(string message)
            : base(message)
        {
        }
    }
}
