using System;

namespace MediaVision.Core.MetadataSource.Tmdb
{
    public class TmdbMetadataServiceException : Exception
    {
        public TmdbMetadataServiceException(string message)
            : base(message)
        {
        }

        public TmdbMetadataServiceException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
