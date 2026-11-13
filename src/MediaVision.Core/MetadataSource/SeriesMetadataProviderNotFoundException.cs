using System;

namespace MediaVision.Core.MetadataSource
{
    public class SeriesMetadataProviderNotFoundException : Exception
    {
        public SeriesMetadataProviderNotFoundException(SeriesMetadataSource source)
            : base($"Metadata provider '{source}' is not registered")
        {
            MetadataSource = source;
        }

        public SeriesMetadataSource MetadataSource { get; }
    }
}
