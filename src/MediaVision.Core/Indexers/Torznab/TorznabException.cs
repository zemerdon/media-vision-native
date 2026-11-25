using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Indexers.Torznab
{
    public class TorznabException : MediaVisionException
    {
        public TorznabException(string message, params object[] args)
            : base(message, args)
        {
        }

        public TorznabException(string message)
            : base(message)
        {
        }
    }
}
