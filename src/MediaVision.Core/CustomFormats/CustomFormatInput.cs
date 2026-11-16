using System.Collections.Generic;
using MediaVision.Core.Languages;
using MediaVision.Core.Movies;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Core.Tv;

namespace MediaVision.Core.CustomFormats
{
    public class CustomFormatInput
    {
        public ParsedEpisodeInfo EpisodeInfo { get; set; }
        public Series Series { get; set; }
        public ParsedMovieInfo MovieInfo { get; set; }
        public Movie Movie { get; set; }
        public long Size { get; set; }
        public IndexerFlags IndexerFlags { get; set; }
        public List<Language> Languages { get; set; }
        public string Filename { get; set; }
        public ReleaseType ReleaseType { get; set; }

        public string ReleaseTitle => MovieInfo?.ReleaseTitle ?? EpisodeInfo?.ReleaseTitle;
        public string ReleaseGroup => MovieInfo?.ReleaseGroup ?? EpisodeInfo?.ReleaseGroup;
        public QualityModel Quality => MovieInfo?.Quality ?? EpisodeInfo?.Quality;

        public CustomFormatInput()
        {
            Languages = new List<Language>();
        }

        // public CustomFormatInput(ParsedEpisodeInfo episodeInfo, Series series)
        // {
        //     EpisodeInfo = episodeInfo;
        //     Series = series;
        // }
        //
        // public CustomFormatInput(ParsedEpisodeInfo episodeInfo, Series series, long size, List<Language> languages)
        // {
        //     EpisodeInfo = episodeInfo;
        //     Series = series;
        //     Size = size;
        //     Languages = languages;
        // }
        //
        // public CustomFormatInput(ParsedEpisodeInfo episodeInfo, Series series, long size, List<Language> languages, string filename)
        // {
        //     EpisodeInfo = episodeInfo;
        //     Series = series;
        //     Size = size;
        //     Languages = languages;
        //     Filename = filename;
        // }
    }
}
