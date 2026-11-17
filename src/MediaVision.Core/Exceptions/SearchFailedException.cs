using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Exceptions
{
    public class SearchFailedException : MediaVisionException
    {
        public SearchFailedException(string message)
            : base(message)
        {
        }
    }
}
