using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.Download;

public class ResolveDownloadClientException : MediaVisionClientException
{
    public ResolveDownloadClientException(string message, params object[] args)
        : base(HttpStatusCode.BadRequest, message, args)
    {
    }
}
