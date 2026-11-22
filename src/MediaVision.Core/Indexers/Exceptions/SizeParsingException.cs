using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Indexers.Exceptions
{
    public class SizeParsingException : MediaVisionException
    {
        public SizeParsingException(string message, params object[] args)
            : base(message, args)
        {
        }
    }
}
