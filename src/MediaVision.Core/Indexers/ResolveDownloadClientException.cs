using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.Indexers;

public class ResolveIndexerException : MediaVisionClientException
{
    public ResolveIndexerException(string message, params object[] args)
        : base(HttpStatusCode.BadRequest, message, args)
    {
    }
}
