namespace MediaVision.Core.MetadataSource.Imdb;

public class ImdbRatingEntry
{
    public string ImdbId { get; set; }
    public double AverageRating { get; set; }
    public long NumVotes { get; set; }
}
