using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;

namespace MediaVision.Core.Movies.Commands
{
    /// <summary>
    /// Long-running Movie-only metadata refresh. Empty MovieIds are NEVER
    /// interpreted as all unless All was explicitly provided.
    /// </summary>
    public class RefreshMoviesCommand : Command
    {
        public bool All { get; set; }
        public List<int> MovieIds { get; set; } = new List<int>();

        public override bool SendUpdatesToClient => true;
        public override bool UpdateScheduledTask => false;
        public override bool IsLongRunning => true;
        public override string CompletionMessage => "Movie metadata refresh completed";
    }
}
