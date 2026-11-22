using System;
using System.Collections.Generic;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    /// <summary>
    /// Provider-specific series/episode metadata used by Media Vision.
    /// This interface intentionally does not inherit MediaVision's legacy single-instance
    /// metadata interfaces, because multiple provider implementations must coexist.
    /// </summary>
    public interface ISeriesMetadataProvider
    {
        SeriesMetadataSource Source { get; }
        Tuple<Series, List<Episode>> GetSeriesInfo(Series series);
    }
}
