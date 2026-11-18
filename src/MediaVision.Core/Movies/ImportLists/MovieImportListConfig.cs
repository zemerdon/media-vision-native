using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.ImportLists;

public enum MovieImportListCleanLibraryLevel
{
    Disabled = 0,
    LogOnly = 1,
    KeepAndUnmonitor = 2,
    RemoveAndKeep = 3,
    RemoveAndDelete = 4
}

public class MovieImportListConfig : ModelBase
{
    public static MovieImportListConfig Default => new()
    {
        CleanLibraryLevel = MovieImportListCleanLibraryLevel.Disabled
    };

    public MovieImportListCleanLibraryLevel CleanLibraryLevel { get; set; }
}
