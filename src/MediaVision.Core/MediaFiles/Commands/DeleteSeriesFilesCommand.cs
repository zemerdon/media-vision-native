using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.MediaFiles.Commands
{
    public class DeleteSeriesFilesCommand : Command
    {
        public List<int> SeriesIds { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;

        public DeleteSeriesFilesCommand()
        {
            SeriesIds = new List<int>();
        }
    }
}
