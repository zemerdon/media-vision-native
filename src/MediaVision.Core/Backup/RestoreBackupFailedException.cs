using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.Backup
{
    public class RestoreBackupFailedException : MediaVisionClientException
    {
        public RestoreBackupFailedException(HttpStatusCode statusCode, string message, params object[] args)
            : base(statusCode, message, args)
        {
        }

        public RestoreBackupFailedException(HttpStatusCode statusCode, string message)
            : base(statusCode, message)
        {
        }
    }
}
