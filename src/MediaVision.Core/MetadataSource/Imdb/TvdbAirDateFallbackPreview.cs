using System.Collections.Generic;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public sealed class TvdbAirDateFallbackCandidate
    {
        public int TvdbEpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string Title { get; set; }
        public string AirDate { get; set; }
        public System.DateTime? AirDateUtc { get; set; }
        public string VerificationToken { get; set; }
    }

    public sealed class TvdbAirDateFallbackRow
    {
        public int EpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string ImdbEpisodeId { get; set; }
        public string ImdbTitle { get; set; }
        public string TvdbTitle { get; set; }
        public int TvdbEpisodeId { get; set; }
        public string AirDate { get; set; }
        public System.DateTime? AirDateUtc { get; set; }
        public string Status { get; set; } = "unmatched";
        public string Reason { get; set; }
        public string VerificationToken { get; set; }
        public List<TvdbAirDateFallbackCandidate> Candidates { get; set; } = new();
    }

    public sealed class TvdbAirDateFallbackPreview
    {
        public int SeriesId { get; set; }
        public string SeriesTitle { get; set; }
        public string ImdbId { get; set; }
        public int TvdbId { get; set; }
        public string MetadataOwner { get; set; } = "imdb";
        public string DateSource { get; set; } = "tvdb";
        public List<TvdbAirDateFallbackRow> Episodes { get; set; } = new();
        public List<string> Blockers { get; set; } = new();
        public int Verified => Episodes.FindAll(row => row.Status == "verified").Count;
        public int Review => Episodes.FindAll(row => row.Status == "review").Count;
        public int Unmatched => Episodes.FindAll(row => row.Status == "unmatched").Count;
    }
}
