using System.Collections.Generic;
using MediaVision.Core.Languages;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Parser.Model
{
    public class ParsedMovieInfo
    {
        public ParsedMovieInfo()
        {
            Languages = new List<Language>();
        }

        public string MovieTitle { get; set; }
        public string OriginalTitle { get; set; }
        public string ReleaseTitle { get; set; }
        public QualityModel Quality { get; set; }
        public List<Language> Languages { get; set; }
        public string ReleaseGroup { get; set; }
        public string Edition { get; set; }
        public string HardcodedSubs { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }

        public override string ToString()
        {
            return $"{MovieTitle} ({Year}) - {Quality}";
        }
    }
}
