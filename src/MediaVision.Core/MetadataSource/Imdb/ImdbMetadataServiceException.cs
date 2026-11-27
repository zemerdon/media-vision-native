using System;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbMetadataServiceException : Exception
    {
        public ImdbMetadataServiceException(string message)
            : base(message)
        {
        }

        public ImdbMetadataServiceException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
