using System;

namespace MediaVision.Core.Optimization;

// Shared raster validation for actual completed Movie/Series video, not
// the indexer's claimed resolution. Allow cinema aspect ratios and 4:3 HD.
public static class OptimizationVideoResolution
{
    public static bool Matches(int expectedResolution, int width, int height)
    {
        if (expectedResolution <= 0 || width <= 0 || height <= 0)
        {
            return false;
        }

        var longer = Math.Max(width, height);
        var shorter = Math.Min(width, height);
        var cinematic = longer >= expectedResolution * 1.70 &&
            shorter >= expectedResolution * 0.65;
        var conventional = longer >= expectedResolution * 1.20 &&
            shorter >= expectedResolution * 0.94;
        return cinematic || conventional;
    }
}
