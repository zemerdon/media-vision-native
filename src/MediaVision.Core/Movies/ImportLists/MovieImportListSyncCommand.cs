using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListSyncCommand : Command
    {
        public int? DefinitionId { get; set; }

        public MovieImportListSyncCommand()
        {
        }

        public MovieImportListSyncCommand(int? definitionId)
        {
            DefinitionId = definitionId;
        }

        public override bool SendUpdatesToClient => true;

        public override bool UpdateScheduledTask => !DefinitionId.HasValue;
    }
}
