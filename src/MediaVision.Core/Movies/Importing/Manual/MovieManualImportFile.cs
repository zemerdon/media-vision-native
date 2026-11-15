using System;
using System.Collections.Generic;
using MediaVision.Common.Extensions;
using MediaVision.Core.Languages;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Importing.Manual;

public class MovieManualImportFile : IEquatable<MovieManualImportFile>
{
    public string Path { get; set; }
    public string FolderName { get; set; }
    public int MovieId { get; set; }
    public QualityModel Quality { get; set; } = new();
    public List<Language> Languages { get; set; } = [];
    public string ReleaseGroup { get; set; }
    public string Edition { get; set; }
    public int IndexerFlags { get; set; }
    public string DownloadId { get; set; }

    public bool Equals(MovieManualImportFile other)
    {
        return other != null && Path.PathEquals(other.Path);
    }

    public override bool Equals(object obj)
    {
        return obj is MovieManualImportFile other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Path != null ? Path.GetHashCode() : 0;
    }
}
