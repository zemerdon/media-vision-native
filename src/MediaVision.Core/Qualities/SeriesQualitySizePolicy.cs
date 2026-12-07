using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Tv;

namespace MediaVision.Core.Qualities
{
    // Series-only policy: neither the Movies profile nor the Movies quality
    // definition service is a fallback for Series decisions.
    public static class SeriesQualitySizePolicy
    {
        public enum Failure
        {
            None,
            UnknownSize,
            UnknownRuntime,
            UnknownQuality,
            BelowMinimum,
            AboveMaximum
        }

        public readonly record struct Result(Failure Reason, string Message)
        {
            public bool Accepted => Reason == Failure.None;
        }

        public static Result Check(
            Series series,
            IEnumerable<Episode> episodes,
            Quality quality,
            long size,
            int fallbackRuntime,
            IQualityDefinitionService definitions)
        {
            if (size <= 0)
            {
                return new Result(Failure.UnknownSize, "Series release or file size is unknown; automatic processing requires a measured size");
            }

            if (series?.QualityProfile?.Value?.Items == null || quality == null)
            {
                return new Result(Failure.UnknownQuality, "Series quality profile or parsed quality is missing; cannot validate size");
            }

            var item = series.QualityProfile.Value.Items
                .Where(group => group != null)
                .SelectMany(group => group.Quality == null
                    ? group.Items ?? new List<Profiles.Qualities.QualityProfileQualityItem>()
                    : new List<Profiles.Qualities.QualityProfileQualityItem> { group })
                .FirstOrDefault(candidate => candidate.Quality?.Id == quality.Id);

            if (item == null)
            {
                return new Result(Failure.UnknownQuality, "Parsed Series quality is absent from the quality profile; cannot validate size");
            }

            var allEpisodes = episodes?.ToList();
            if (allEpisodes == null || allEpisodes.Count == 0)
            {
                return new Result(Failure.UnknownRuntime, "No verified Series episodes are associated with the release or file");
            }

            // A season pack/multi-episode file is checked against the total
            // verified runtime, not a single episode's allocation.
            long runtime = 0;
            foreach (var episode in allEpisodes)
            {
                var minutes = episode?.Runtime > 0 ? episode.Runtime : fallbackRuntime;
                if (minutes <= 0)
                {
                    return new Result(Failure.UnknownRuntime, "Series episode runtime is unknown; automatic size validation is unsafe");
                }

                runtime += minutes;
            }

            var minimum = item.MinSize;
            var maximum = item.MaxSize;

            if (!minimum.HasValue || !maximum.HasValue)
            {
                // A null legacy profile value means 'not supplied', not a
                // request for unlimited. Explicit 0 remains an override.
                var definition = definitions.Get(quality);
                if (definition == null)
                {
                    return new Result(Failure.UnknownQuality, "Saved Series quality definition is missing; cannot validate size");
                }

                minimum ??= definition.MinSize;
                maximum ??= definition.MaxSize;
            }

            if (minimum is > 0 && size < minimum.Value.Megabytes() * runtime)
            {
                return new Result(Failure.BelowMinimum,
                    QualitySizeRejectionMessage.Describe("Series", size, runtime, minimum.Value, false));
            }

            if (maximum is > 0 && size > maximum.Value.Megabytes() * runtime)
            {
                return new Result(Failure.AboveMaximum,
                    QualitySizeRejectionMessage.Describe("Series", size, runtime, maximum.Value, true));
            }

            return new Result(Failure.None, string.Empty);
        }
    }
}
