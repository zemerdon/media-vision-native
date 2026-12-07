using System;

namespace MediaVision.Core.MetadataSource
{
    public class MovieMetadataProviderNotFoundException : Exception
    {
        public MovieMetadataProviderNotFoundException(MovieMetadataSource source)
            : base($"Movie metadata provider {source} is not registered")
        {
            MetadataSource = source;
        }

        public MovieMetadataSource MetadataSource { get; }
    }
}
