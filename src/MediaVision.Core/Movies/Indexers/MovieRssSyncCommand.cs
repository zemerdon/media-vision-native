using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Indexers;

public class MovieRssSyncCommand : Command
{
    public override bool SendUpdatesToClient => true;
    public override bool IsLongRunning => true;
}
