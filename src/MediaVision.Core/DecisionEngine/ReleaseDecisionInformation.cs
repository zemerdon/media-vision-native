using System.Collections.Generic;
using MediaVision.Core.IndexerSearch.Definitions;

namespace MediaVision.Core.DecisionEngine;

public class ReleaseDecisionInformation
{
    internal Dictionary<int, int> SeriesMedianRuntimes { get; } = new();

    public bool PushedRelease { get; set; }
    public SearchCriteriaBase SearchCriteria { get; set; }

    public ReleaseDecisionInformation()
    {
        PushedRelease = false;
        SearchCriteria = null;
    }

    public ReleaseDecisionInformation(bool pushedRelease, SearchCriteriaBase searchCriteria)
    {
        PushedRelease = pushedRelease;
        SearchCriteria = searchCriteria;
    }
}
