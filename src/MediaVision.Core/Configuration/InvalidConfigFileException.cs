using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Configuration
{
    public class InvalidConfigFileException : MediaVisionException
    {
        public InvalidConfigFileException(string message)
            : base(message)
        {
        }

        public InvalidConfigFileException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
