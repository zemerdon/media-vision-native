using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieNamingConfigResource : RestResource
    {
        public bool RenameMovies { get; set; }
        public bool ReplaceIllegalCharacters { get; set; }
        public int ColonReplacementFormat { get; set; }
        public string CustomColonReplacementFormat { get; set; }
        public string StandardMovieFormat { get; set; }
        public string MovieFolderFormat { get; set; }
    }
}
