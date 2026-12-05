using System.Collections.Generic;
using MediaVision.Core.Languages;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieParseResource : RestResource
    {
        public string Title { get; set; }
        public string ParsedMovieTitle { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
        public QualityModel Quality { get; set; }
        public List<Language> Languages { get; set; }
        public string ReleaseGroup { get; set; }
        public MovieMatchType MatchType { get; set; }
        public MovieResource Movie { get; set; }
    }
}
