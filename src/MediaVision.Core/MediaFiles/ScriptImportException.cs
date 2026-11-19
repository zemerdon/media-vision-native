using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.MediaFiles
{
    public class ScriptImportException : MediaVisionException
    {
        public ScriptImportException(string message)
            : base(message)
        {
        }

        public ScriptImportException(string message, params object[] args)
            : base(message, args)
        {
        }

        public ScriptImportException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
