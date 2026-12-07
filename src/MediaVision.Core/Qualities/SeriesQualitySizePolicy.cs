using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Tv;
using NLog;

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
            IEpisodeService episodeService,
            IQualityDefinitionService definitions,
            Logger logger,
            IDictionary<int, int> medianRuntimeCache = null)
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

            // Use a single shared policy for search and actual-file import.
            // Metadata is never rewritten with an estimated runtime.
            long runtime = 0;
            var estimated = false;
            var median = new Lazy<int>(() => GetMedianRuntime(series, episodeService, medianRuntimeCache));
            foreach (var episode in allEpisodes)
            {
                var minutes = episode?.Runtime ?? 0;
                if (minutes <= 0 && episode != null)
                {
                    minutes = series.Runtime;
                    if (minutes <= 0 && episode.SeasonNumber > 0)
                    {
                        minutes = median.Value;
                        if (minutes > 0)
                        {
                            estimated = true;
                            logger.Debug("Using same-Series median runtime estimate of {0} minutes for episode {1}", minutes, episode.Id);
                        }
                    }
                }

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
                    QualitySizeRejectionMessage.Describe("Series", size, runtime, minimum.Value, false, estimated));
            }

            if (maximum is > 0 && size > maximum.Value.Megabytes() * runtime)
            {
                return new Result(Failure.AboveMaximum,
                    QualitySizeRejectionMessage.Describe("Series", size, runtime, maximum.Value, true, estimated));
            }

            return new Result(Failure.None, string.Empty);
        }

        private static int GetMedianRuntime(Series series, IEpisodeService episodeService, IDictionary<int, int> cache)
        {
            if (cache == null || series.Id <= 0)
            {
                return MedianRegularRuntime(series, episodeService);
            }

            if (!cache.TryGetValue(series.Id, out var runtime))
            {
                runtime = MedianRegularRuntime(series, episodeService);
                cache.Add(series.Id, runtime);
            }

            return runtime;
        }

        private static int MedianRegularRuntime(Series series, IEpisodeService episodeService)
        {
            if (series.Id <= 0)
            {
                return 0;
            }

            // Ignore specials, unknown runtimes, unrelated rows and duplicate
            // episode numbers. Conflicting duplicates are not reliable evidence.
            var values = (episodeService.GetEpisodeBySeries(series.Id) ?? new List<Episode>())
                .Where(e => e != null && e.SeriesId == series.Id && e.SeasonNumber > 0 &&
                    e.EpisodeNumber > 0 && e.Runtime > 0)
                .GroupBy(e => (e.SeasonNumber, e.EpisodeNumber))
                .Where(g => g.Select(e => e.Runtime).Distinct().Count() == 1)
                .Select(g => g.First().Runtime)
                .OrderBy(value => value)
                .ToArray();

            if (values.Length < 3)
            {
                return 0;
            }

            var middle = values.Length / 2;
            return values.Length % 2 == 1
                ? values[middle]
                : (int)(((long)values[middle - 1] + values[middle] + 1) / 2);
        }
    }
}
