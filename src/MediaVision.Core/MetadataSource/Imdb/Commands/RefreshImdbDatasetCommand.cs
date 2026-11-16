using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.MetadataSource.Imdb.Commands
{
    public class RefreshImdbDatasetCommand : Command
    {
        public override bool RequiresDiskAccess => true;
        public override bool IsLongRunning => true;
        public override string CompletionMessage => "IMDb dataset index refreshed";
    }
}
