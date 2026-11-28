using System.Collections.Generic;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Profiles.Releases;

public class MovieReleaseProfile : ModelBase
{
    public MovieReleaseProfile()
    {
        Enabled = true;
        Required = new List<string>();
        Ignored = new List<string>();
        Tags = new HashSet<int>();
    }

    public string Name { get; set; }
    public bool Enabled { get; set; }
    public List<string> Required { get; set; }
    public List<string> Ignored { get; set; }
    public int IndexerId { get; set; }
    public HashSet<int> Tags { get; set; }
}
