namespace MediaVision.Core.Movies.Importing;

public enum MovieImportRejectionReason
{
    None = 0,
    AlreadyImported = 1,
    NoAudio = 2,
    StillDownloading = 3,
    GrabMismatch = 4,
    NotUpgrade = 5,
    UnknownMovie = 6,
    MultipleExistingFiles = 7,
    BelowMinimumSize = 8,
    AboveMaximumSize = 9,
    InvalidSize = 10,
    InvalidMedia = 11
}

public class MovieImportDecision
{
    public bool Accepted { get; init; }
    public MovieImportRejectionReason Reason { get; init; }
    public string Message { get; init; }

    public static MovieImportDecision Accept()
    {
        return new MovieImportDecision
        {
            Accepted = true,
            Reason = MovieImportRejectionReason.None
        };
    }

    public static MovieImportDecision Reject(
        MovieImportRejectionReason reason,
        string message)
    {
        return new MovieImportDecision
        {
            Accepted = false,
            Reason = reason,
            Message = message
        };
    }
}
