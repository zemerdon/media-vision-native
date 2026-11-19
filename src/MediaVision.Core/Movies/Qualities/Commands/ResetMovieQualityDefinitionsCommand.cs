using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Qualities.Commands;

public class ResetMovieQualityDefinitionsCommand : Command
{
    public bool ResetTitles { get; set; }

    public ResetMovieQualityDefinitionsCommand(bool resetTitles = false)
    {
        ResetTitles = resetTitles;
    }
}
