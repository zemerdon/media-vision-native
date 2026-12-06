using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbMoviePresentationEnricher
    {
        void Enrich(Movie movie);
    }
}
