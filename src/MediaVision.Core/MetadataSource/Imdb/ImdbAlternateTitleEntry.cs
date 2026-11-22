namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbAlternateTitleEntry
    {
        public int Ordering { get; set; }
        public string Title { get; set; }
        public string Region { get; set; }
        public string Language { get; set; }
        public string Types { get; set; }
        public string Attributes { get; set; }
        public bool? IsOriginalTitle { get; set; }
    }
}
