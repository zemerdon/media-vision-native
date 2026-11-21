using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Indexers.Exceptions
{
    public class UnsupportedFeedException : MediaVisionException
    {
        public UnsupportedFeedException(string message, params object[] args)
            : base(message, args)
        {
        }

        public UnsupportedFeedException(string message)
            : base(message)
        {
        }
    }
}
