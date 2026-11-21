namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbEpisodeEntry
    {
        public long Tconst { get; set; }
        public long ParentTconst { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string PrimaryTitle { get; set; }
        public string OriginalTitle { get; set; }
        public int RuntimeMinutes { get; set; }
    }
}
