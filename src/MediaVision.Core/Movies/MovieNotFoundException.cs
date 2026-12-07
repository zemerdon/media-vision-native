using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Movies
{
    public class MovieNotFoundException : MediaVisionException
    {
        public MovieNotFoundException(string message)
            : base(message)
        {
        }
    }
}
