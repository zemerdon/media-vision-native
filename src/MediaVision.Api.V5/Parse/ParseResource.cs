using MediaVision.Api.V5.CustomFormats;
using MediaVision.Api.V5.Episodes;
using MediaVision.Api.V5.Series;
using MediaVision.Core.Languages;
using MediaVision.Core.Parser.Model;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Parse;

public class ParseResource : RestResource
{
    public string? Title { get; set; }
    public ParsedEpisodeInfo? ParsedEpisodeInfo { get; set; }
    public SeriesResource? Series { get; set; }
    public List<EpisodeResource>? Episodes { get; set; }
    public List<Language>? Languages { get; set; }
    public List<CustomFormatResource>? CustomFormats { get; set; }
    public int CustomFormatScore { get; set; }
}
