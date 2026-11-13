using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Update
{
    public class UpdateFailedException : MediaVisionException
    {
        public UpdateFailedException(string message, params object[] args)
            : base(message, args)
        {
        }

        public UpdateFailedException(string message)
            : base(message)
        {
        }
    }
}
