using System;
using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.Languages;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.MediaFiles
{
    public class MovieFile : ModelBase
    {
        public int MovieId { get; set; }
        public string RelativePath { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public DateTime DateAdded { get; set; }
        public string OriginalFilePath { get; set; }
        public string SourceTitle { get; set; }
        public string DownloadId { get; set; }
        public string ReleaseGroup { get; set; }
        public QualityModel Quality { get; set; }
        public string Edition { get; set; }
        public List<Language> Languages { get; set; } = new List<Language>();
        public IndexerFlags IndexerFlags { get; set; }
        public MediaInfoModel MediaInfo { get; set; }
        public List<int> CustomFormatIds { get; set; } = new List<int>();

        public override string ToString()
        {
            return $"[{Id}] {RelativePath}";
        }
    }
}
