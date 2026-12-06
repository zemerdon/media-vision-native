using System.Collections.Generic;
using MediaVision.Core.Languages;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Importing.Manual;

public class MovieManualImportItem
{
    public string Path { get; set; }
    public string RelativePath { get; set; }
    public string FolderName { get; set; }
    public string Name { get; set; }
    public long Size { get; set; }
    public Movie Movie { get; set; }
    public int? MovieFileId { get; set; }
    public QualityModel Quality { get; set; } = new();
    public List<Language> Languages { get; set; } = new();
    public string ReleaseGroup { get; set; }
    public string Edition { get; set; }
    public string DownloadId { get; set; }
    public List<MovieCustomFormat> CustomFormats { get; set; } = new();
    public int CustomFormatScore { get; set; }
    public int IndexerFlags { get; set; }
    public MovieImportDecision Decision { get; set; } = MovieImportDecision.Accept();
}
