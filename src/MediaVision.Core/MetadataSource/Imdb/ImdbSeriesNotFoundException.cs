namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbSeriesNotFoundException : ImdbMetadataServiceException
    {
        public ImdbSeriesNotFoundException(string imdbId)
            : base($"IMDb Series ID {imdbId} was not found by the configured Media Vision Series metadata source")
        {
            ImdbId = imdbId;
        }

        public string ImdbId { get; }
    }
}
