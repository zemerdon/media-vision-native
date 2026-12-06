using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Importing.Manual;

public class MovieManualImportCommand : Command
{
    public List<MovieManualImportFile> Files { get; set; } = [];
    public MovieImportMode ImportMode { get; set; } = MovieImportMode.Auto;

    public override bool SendUpdatesToClient => true;
    public override bool RequiresDiskAccess => true;
}
