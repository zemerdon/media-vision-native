namespace MediaVision.Core.Tv
{
    public static class SeriesTitleNormalizer
    {
        public static string Normalize(string title, int tvdbId)
        {
            // Sorting must depend on the actual title, not a curated list
            // of provider IDs or exceptions for individual shows.
            return Parser.Parser.NormalizeTitle(title).ToLower();
        }
    }
}
