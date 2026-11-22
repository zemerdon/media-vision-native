using System.Collections.Generic;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Optimization;

namespace MediaVision.Core.IndexerSearch
{
    public class OptimizeMovieCommand : Command
    {
        public bool All { get; set; }
        public List<int> MovieIds { get; set; } = new List<int>();
        public int MinimumSavingsPercent { get; set; } =
            SizeOptimizationPolicy.DefaultMinimumSavingsPercent;

        public bool PreviewOnly { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool IsLongRunning => true;
    }
}
