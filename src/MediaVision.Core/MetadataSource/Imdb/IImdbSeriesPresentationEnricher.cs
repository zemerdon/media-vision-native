using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbSeriesPresentationEnricher
    {
        void Enrich(Series series);
    }
}
