using System.Collections.Generic;

namespace MediaVision.Core.MetadataSource.Imdb;

public class ImdbCrewEntry
{
    public string ImdbId { get; set; }
    public List<string> DirectorIds { get; set; } = new();
    public List<string> WriterIds { get; set; } = new();
}

public class ImdbPrincipalEntry
{
    public string ImdbId { get; set; }
    public int Ordering { get; set; }
    public string NameId { get; set; }
    public string Category { get; set; }
    public string Job { get; set; }
    public string Characters { get; set; }
    public string PrimaryName { get; set; }
}

public class ImdbNameEntry
{
    public string NameId { get; set; }
    public string PrimaryName { get; set; }
}
