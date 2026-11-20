using System.Collections.Generic;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource.Imdb
{
    // Preview is read-only. Safe candidates can be filled during IMDb refresh;
    // ambiguous rows require a separately confirmed operator decision.
    public interface IImdbEpisodeAirDateEnricher
    {
        TvdbAirDateFallbackPreview Preview(Series imdbSeries, IList<Episode> imdbEpisodes);
        void FillMissingAirDates(Series imdbSeries, IList<Episode> imdbEpisodes);
    }
}
