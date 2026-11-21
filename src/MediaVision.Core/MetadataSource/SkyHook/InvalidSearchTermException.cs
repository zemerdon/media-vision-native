using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.MetadataSource.SkyHook;

public class InvalidSearchTermException : MediaVisionClientException
{
    public InvalidSearchTermException(string message, params object[] args)
        : base(HttpStatusCode.BadRequest, message, args)
    {
    }
}
