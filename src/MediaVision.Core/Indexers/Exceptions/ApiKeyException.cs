using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Indexers.Exceptions
{
    public class ApiKeyException : MediaVisionException
    {
        public ApiKeyException(string message, params object[] args)
            : base(message, args)
        {
        }

        public ApiKeyException(string message)
            : base(message)
        {
        }
    }
}
