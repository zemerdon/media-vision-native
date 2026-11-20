using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.MediaFiles.Commands
{
    public class RenameSeriesCommand : Command
    {
        public List<int> SeriesIds { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;

        public RenameSeriesCommand()
        {
            SeriesIds = new List<int>();
        }
    }
}
