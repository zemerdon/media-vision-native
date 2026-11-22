using System.Collections.Generic;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Languages;
using MediaVision.Core.Movies;

namespace MediaVision.Core.Parser.Model
{
    public enum MovieMatchType
    {
        None = 0,
        ImdbId = 1,
        Title = 2
    }

    public class RemoteMovie
    {
        public ReleaseInfo Release { get; set; }
        public ParsedMovieInfo ParsedMovieInfo { get; set; }
        public Movie Movie { get; set; }
        public MovieMatchType MatchType { get; set; }
        public bool MovieRequested { get; set; }
        public bool UserInvokedSearch { get; set; }
        public bool DownloadAllowed { get; set; }
        public int? OptimizationMinimumSavingsPercent { get; set; }
        public List<CustomFormat> CustomFormats { get; set; } = new List<CustomFormat>();
        public int CustomFormatScore { get; set; }
        public List<DownloadRejection> Rejections { get; set; } = new List<DownloadRejection>();
        public TorrentSeedConfiguration SeedConfiguration { get; set; }
        public ReleaseSourceType ReleaseSource { get; set; }
        public List<Language> Languages { get; set; } = new List<Language>();
    }
}
