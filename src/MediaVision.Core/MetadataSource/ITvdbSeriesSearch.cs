using System.Collections.Generic;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    /// <summary>
    /// Transitional search contract for the existing SkyHook/TVDB-backed search implementation.
    /// Application callers should use ISearchForNewSeries, which routes provider-specific lookups.
    /// </summary>
    public interface ITvdbSeriesSearch
    {
        List<Series> SearchForNewSeries(string title);
        List<Series> SearchImportSeries(string title);
        Series GetImportSeriesByTvdbId(int tvdbId);
        List<Series> SearchForNewSeriesByImdbId(string imdbId);
        List<Series> SearchForNewSeriesByAniListId(int aniListId);
        List<Series> SearchForNewSeriesByTmdbId(int tmdbId);
        List<Series> SearchForNewSeriesByMyAnimeListId(int malId);
    }
}
