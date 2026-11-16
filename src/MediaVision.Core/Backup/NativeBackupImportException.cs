using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.Backup
{
    public class NativeBackupImportException : MediaVisionClientException
    {
        public NativeBackupImportException(
            HttpStatusCode statusCode,
            string message,
            params object[] args)
            : base(statusCode, message, args)
        {
        }
    }
}
