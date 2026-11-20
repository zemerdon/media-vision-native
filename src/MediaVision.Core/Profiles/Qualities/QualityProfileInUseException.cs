using System.Net;
using MediaVision.Core.Exceptions;

namespace MediaVision.Core.Profiles.Qualities
{
    public class QualityProfileInUseException : MediaVisionClientException
    {
        public QualityProfileInUseException(string name)
            : base(HttpStatusCode.BadRequest, "QualityProfile [{0}] is in use.", name)
        {
        }
    }
}
