using System.Collections.Generic;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    public interface ISearchForNewSeries
    {
        List<Series> SearchForNewSeries(string title);

        // A lightweight title/identity lookup for Library Import: avoid
        // remote presentation enrichment for every candidate result.
        List<Series> SearchForNewSeriesImport(string title) =>
            SearchForNewSeries(title);

        // Optional import-only season observations. Other lookup paths are
        // unchanged and providers without season metadata stay usable.
        List<Series> SearchForNewSeriesImport(
            string title, IReadOnlyCollection<int> observedSeasons) =>
            SearchForNewSeriesImport(title);

        // Genuine Series-only independent TVDB verification. Returning an IMDb
        // result here would be self-corroboration, not independent evidence.
        List<Series> SearchForNewSeriesIndependent(string title) =>
            new List<Series>();

        // Read-only, manager-owned physical-label identity proof.
        List<Series> VerifyImportDirectoryIdentity(
            string parent,
            IReadOnlyCollection<string> labels,
            IReadOnlyCollection<int> seasons,
            int datedSeasonCount) => new List<Series>();

        SeriesImportMatchDecision DecideImportMatch(SeriesImportMatchRequest request) =>
            new SeriesImportMatchDecision { Reason = "independent_identity_unverified" };

        List<Series> SearchForNewSeriesByImdbId(string imdbId);
        List<Series> SearchForNewSeriesByAniListId(int aniListId);
        List<Series> SearchForNewSeriesByTmdbId(int tmdbId);
        List<Series> SearchForNewSeriesByMyAnimeListId(int malId);
    }
}
