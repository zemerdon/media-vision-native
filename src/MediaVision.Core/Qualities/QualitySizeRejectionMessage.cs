using System;
using MediaVision.Common.Extensions;

namespace MediaVision.Core.Qualities
{
    // Presentation only: the owning manager supplies its effective limit.
    public static class QualitySizeRejectionMessage
    {
        public static string Describe(string manager, long size, long runtime, double limit, bool aboveMaximum, bool estimated = false)
        {
            var allowance = limit.Megabytes() * runtime;
            var rate = size / (1024m * 1024m * runtime);
            var required = (aboveMaximum ? Math.Ceiling(rate * 10) : Math.Floor(rate * 10)) / 10;
            var direction = aboveMaximum ? "maximum" : "minimum";
            var comparison = aboveMaximum ? "exceeds" : "is below";
            var adjustment = aboveMaximum ? "at least" : "at most";
            var runtimeDescription = estimated ? "minutes (including same-Series median runtime estimates)" : "verified minutes";
            return FormattableString.Invariant($"{size.SizeSuffix()} {comparison} the {manager} {direction} for {runtime} {runtimeDescription}. Current {direction}: {limit:G} MiB/min ({allowance.SizeSuffix()} total). Required {direction}: {adjustment} {required:F1} MiB/min to pass this size check.");
        }
    }
}
