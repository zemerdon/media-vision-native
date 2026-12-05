using System;
using System.Net;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Exceptions
{
    public class MediaVisionClientException : MediaVisionException
    {
        public HttpStatusCode StatusCode { get; private set; }

        public MediaVisionClientException(HttpStatusCode statusCode, string message, params object[] args)
            : base(message, args)
        {
            StatusCode = statusCode;
        }

        public MediaVisionClientException(HttpStatusCode statusCode, string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
            StatusCode = statusCode;
        }

        public MediaVisionClientException(HttpStatusCode statusCode, string message)
            : base(message)
        {
            StatusCode = statusCode;
        }
    }
}
