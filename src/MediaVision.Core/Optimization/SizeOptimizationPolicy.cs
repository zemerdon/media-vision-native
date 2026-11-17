using System;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Optimization
{
    /// <summary>
    /// Size-based replacements are separate from normal quality upgrades.
    /// A zero-percent threshold follows Quality Profile preferences without
    /// blocking a valid profile-compliant improvement.
    /// Never permit a quality/revision/custom-format downgrade for a size
    /// reduction. The candidate must be closer to the profile preference,
    /// or correct an existing file above the maximum size.
    /// </summary>
    public static class SizeOptimizationPolicy
    {
        public const int DefaultMinimumSavingsPercent = 0;
        public const int MinimumSavingsPercent = 0;
        public const int MaximumSavingsPercent = 90;

        public static bool IsValidPercentage(int minimumSavingsPercent)
        {
            return minimumSavingsPercent >= MinimumSavingsPercent &&
                   minimumSavingsPercent <= MaximumSavingsPercent;
        }

        public static bool CanReplace(
            QualityProfile profile,
            QualityModel existingQuality,
            QualityModel candidateQuality,
            long existingBytes,
            long candidateBytes,
            int runtimeMinutes,
            double? minimumSize,
            double? preferredSize,
            double? maximumSize,
            int existingCustomFormatScore,
            int candidateCustomFormatScore,
            int minimumSavingsPercent)
        {
            if (!IsValidPercentage(minimumSavingsPercent) ||
                profile == null ||
                !profile.UpgradeAllowed ||
                existingQuality?.Quality == null ||
                candidateQuality?.Quality == null ||
                existingBytes <= 0 ||
                candidateBytes <= 0 ||
                runtimeMinutes <= 0 ||
                existingQuality.Quality.Id != candidateQuality.Quality.Id ||
                candidateQuality.Revision.CompareTo(existingQuality.Revision) < 0 ||
                candidateCustomFormatScore < existingCustomFormatScore ||
                candidateCustomFormatScore < profile.MinFormatScore ||
                candidateBytes >= existingBytes)
            {
                return false;
            }

            var savings = (1.0 - ((double)candidateBytes / existingBytes)) * 100;
            if (savings + 0.000001 < minimumSavingsPercent)
            {
                return false;
            }

            var bytesPerMiB = 1024.0 * 1024;
            var minimumBytes = minimumSize.GetValueOrDefault() * runtimeMinutes * bytesPerMiB;
            var maximumBytes = maximumSize.GetValueOrDefault() * runtimeMinutes * bytesPerMiB;
            var preferredBytes = preferredSize.GetValueOrDefault() * runtimeMinutes * bytesPerMiB;

            // Quality profiles and release size specifications must agree.
            if ((minimumSize is > 0 && candidateBytes < minimumBytes) ||
                (maximumSize is > 0 && candidateBytes > maximumBytes))
            {
                return false;
            }

            if (maximumSize is > 0 && existingBytes > maximumBytes)
            {
                // Bring a previously oversized file back into compliance.
                return true;
            }

            // Within size bounds, optimize only when the saved preferred
            // size is actually exceeded and the replacement moves closer.
            if (preferredSize is not > 0 ||
                existingBytes <= preferredBytes)
            {
                return false;
            }

            return Math.Abs(candidateBytes - preferredBytes) <
                   Math.Abs(existingBytes - preferredBytes);
        }
    }
}
