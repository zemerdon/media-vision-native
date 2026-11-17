using System.Collections.Generic;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbMetadataLookup
    {
        ImdbTitleEntry GetTitle(string imdbId);
        ImdbTitleEntry GetSeries(string imdbId);
        List<ImdbTitleEntry> SearchTitles(string term, int? year, IReadOnlyCollection<string> titleTypes, int limit = 20);
        List<ImdbAlternateTitleEntry> GetAlternateTitles(string imdbId);
        ImdbRatingEntry GetRating(string imdbId);
        ImdbCrewEntry GetCrew(string imdbId);
        List<ImdbPrincipalEntry> GetPrincipals(string imdbId);
        ImdbNameEntry GetName(string nameId);
        List<ImdbEpisodeEntry> GetEpisodes(string imdbId);
    }
}
