using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource
{
    public interface IMovieMetadataProvider
    {
        MovieMetadataSource Source { get; }
        Movie GetMovieInfo(Movie movie);
    }
}
