using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.Credits;

public class MovieCredit : ModelBase
{
    public int MovieId { get; set; }
    public string PersonImdbId { get; set; }
    public string PersonName { get; set; }
    public string Category { get; set; }
    public string Department { get; set; }
    public string Job { get; set; }
    public string Character { get; set; }
    public int Order { get; set; }
    public MovieCreditType Type { get; set; }
}

public enum MovieCreditType
{
    Cast,
    Crew
}
