using System;
using System.Linq;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Optimization;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.IndexerSearch
{
    public class SeriesOptimizationService : IExecute<OptimizeSeriesCommand>
    {
        private readonly ISeriesService _series;
        private readonly IEpisodeService _episodes;
        private readonly ISearchForReleases _search;
        private readonly IProcessDownloadDecisions _decisions;
        private readonly Logger _logger;

        public SeriesOptimizationService(
            ISeriesService series,
            IEpisodeService episodes,
            ISearchForReleases search,
            IProcessDownloadDecisions decisions,
            Logger logger)
        {
            _series = series;
            _episodes = episodes;
            _search = search;
            _decisions = decisions;
            _logger = logger;
        }

        public void Execute(OptimizeSeriesCommand message)
        {
            if (!SizeOptimizationPolicy.IsValidPercentage(message.MinimumSavingsPercent))
            {
                throw new ArgumentOutOfRangeException(nameof(message.MinimumSavingsPercent));
            }

            var runId = OptimizationRunControl.Begin("series", message.PreviewOnly);
            try
            {
            var selected = message.All
                ? _series.GetAllSeries()
                : _series.GetAllSeries()
                    .Where(series => message.SeriesIds?.Contains(series.Id) == true)
                    .ToList();

            // Snapshot eligible single-episode files once, so progress has
            // a real denominator and multi-episode sources stay protected.
            var eligible = selected.Where(series => series.Monitored)
                .OrderBy(series => series.Id)
                .SelectMany(series => _episodes.GetEpisodeBySeries(series.Id)
                    .Where(episode =>
                        episode.Monitored &&
                        episode.EpisodeFileId > 0 &&
                        episode.AirDateUtc.HasValue &&
                        episode.AirDateUtc.Value <= DateTime.UtcNow)
                    .OrderBy(episode => episode.SeasonNumber)
                    .ThenBy(episode => episode.EpisodeNumber))
                .Where(episode =>
                {
                    var file = episode.EpisodeFile?.Value;
                    return file?.Size > 0 &&
                           file.Quality?.Quality != null &&
                           file.Episodes?.Value?.Count == 1;
                })
                .ToList();

            var total = eligible.Count;
            OptimizationRunControl.SetTotal("series", runId, total);
            var checkedCount = 0;
            var grabbed = 0;
            var lastProgress = DateTime.MinValue;
            _logger.ProgressInfo(
                "OPTIMIZE_PROGRESS series 0/{0} queued=0 title=Preparing", total);
            foreach (var episode in eligible)
            {
                if (OptimizationRunControl.ShouldStop("series", runId))
                {
                    _logger.ProgressInfo(
                        "Series Optimize stopped safely after {0} of {1} episodes.",
                        checkedCount,
                        total);
                    break;
                }

                checkedCount++;
                var currentTitle = (episode.Series?.Title ?? "Series") +
                    $" S{episode.SeasonNumber:00}E{episode.EpisodeNumber:00}";
                var errorsBefore = OptimizationRunControl.Read("series")?.IndexerFailures ?? 0;
                try
                {
                        var releases = _search.OptimizeEpisodeSearch(
                            episode, message.MinimumSavingsPercent)
                            .GetAwaiter().GetResult();

                        // Only pre-approved single-episode replacements may
                        // reach the grabber. Keep the exact Optimize savings
                        // threshold for the completed-download import check.
                        // Reject season packs and cross-episode decisions so a
                        // file shared by other episodes cannot be replaced.
                        var eligibleDecisions = releases
                            .Where(decision =>
                                decision != null &&
                                decision.Approved &&
                                !decision.TemporarilyRejected &&
                                decision.RemoteEpisode?.OptimizationMinimumSavingsPercent ==
                                    message.MinimumSavingsPercent &&
                                decision.RemoteEpisode?.Release != null &&
                                decision.RemoteEpisode?.ParsedEpisodeInfo?.FullSeason == false &&
                                decision.RemoteEpisode?.Episodes?.Count == 1 &&
                                decision.RemoteEpisode.Episodes[0].Id == episode.Id)
                            .ToList();
                        var errorsAfter = OptimizationRunControl.Read("series")?.IndexerFailures ?? errorsBefore;
                        var failedIndexerRequests = Math.Max(0, errorsAfter - errorsBefore);
                        var partial = failedIndexerRequests > 0;
                        OptimizationRunControl.RecordSearch(
                            "series",
                            runId,
                            currentTitle,
                            eligibleDecisions.Count,
                            eligibleDecisions.FirstOrDefault()?.RemoteEpisode?.Release?.Title,
                            partial ? "Incomplete: indexer error" :
                            eligibleDecisions.Count > 0 ? "Eligible at scan time" : "No eligible release found",
                            message.PreviewOnly &&
                                episode.EpisodeFile?.Value?.Episodes?.Value?.Count == 1
                                ? episode.EpisodeFile.Value.Size : null,
                            message.PreviewOnly &&
                                episode.EpisodeFile?.Value?.Episodes?.Value?.Count == 1
                                ? episode.EpisodeFile.Value.RelativePath : null,
                            Math.Max(0, releases.Count - eligibleDecisions.Count),
                            message.PreviewOnly ? eligibleDecisions.Select(decision => new OptimizationReleaseCandidate
                            {
                                Title = decision.RemoteEpisode?.Release?.Title,
                                Indexer = decision.RemoteEpisode?.Release?.Indexer,
                                Quality = decision.RemoteEpisode?.ParsedEpisodeInfo?.Quality?.ToString(),
                                Protocol = decision.RemoteEpisode?.Release?.DownloadProtocol.ToString(),
                                AdvertisedSizeBytes = decision.RemoteEpisode?.Release?.Size > 0
                                    ? decision.RemoteEpisode.Release.Size : null,
                                CustomFormatScore = decision.RemoteEpisode?.CustomFormatScore ?? 0
                            }) : null,
                            episode.EpisodeFile?.Value?.Id.ToString(),
                            message.PreviewOnly
                                ? releases.Where(decision => decision != null && !eligibleDecisions.Contains(decision))
                                    .SelectMany(decision => decision.Rejections.Any()
                                        ? decision.Rejections.Select(rejection => new OptimizationRejectedRelease
                                        {
                                            Title = decision.RemoteEpisode?.Release?.Title,
                                            Indexer = decision.RemoteEpisode?.Release?.Indexer,
                                            Code = rejection.Reason.ToString(),
                                            Reason = rejection.Message
                                        })
                                        : new[]
                                        {
                                            new OptimizationRejectedRelease
                                            {
                                                Title = decision.RemoteEpisode?.Release?.Title,
                                                Indexer = decision.RemoteEpisode?.Release?.Indexer,
                                                Code = decision.RemoteEpisode?.ParsedEpisodeInfo?.FullSeason == true
                                                    ? "SeasonPack" : "EpisodeNotEligible",
                                                Reason = decision.RemoteEpisode?.ParsedEpisodeInfo?.FullSeason == true
                                                    ? "Season-pack releases cannot replace one episode"
                                                    : "Release did not pass single-episode identity or approved Optimize checks"
                                            }
                                        })
                                : null,
                            failedIndexerRequests,
                            OptimizationRunControl.FailedIndexersSince("series", errorsBefore));
                        if (message.PreviewOnly)
                    {
                        if (eligibleDecisions.Count > 0)
                        {
                            grabbed++;
                        }
                    }
                    else
                    {
                        if (eligibleDecisions.Count > 0)
                        {
                            var result = _decisions.ProcessDecisions(eligibleDecisions)
                                .GetAwaiter().GetResult();
                            grabbed += result.Grabbed.Count;
                        }
                    }
                }
                catch (Exception ex)
                {
                    OptimizationRunControl.RecordSearch(
                        "series", runId, currentTitle, 0, null, "Indexer search failed");
                    _logger.Error(
                        ex, "Series Optimize failed for episode ID {0}", episode.Id);
                }

                OptimizationRunControl.Report("series", runId, checkedCount, grabbed, (episode.Series?.Title ?? "Series") + " S" + episode.SeasonNumber + "E" + episode.EpisodeNumber);
                if (checkedCount == total ||
                    DateTime.UtcNow - lastProgress >= TimeSpan.FromSeconds(1))
                {
                    _logger.ProgressInfo(
                        "OPTIMIZE_PROGRESS series {0}/{1} queued={2} title={3} S{4:00}E{5:00}",
                        checkedCount,
                        total,
                        grabbed,
                        episode.Series?.Title ?? "Series",
                        episode.SeasonNumber,
                        episode.EpisodeNumber);
                    lastProgress = DateTime.UtcNow;
                }
            }

            if (message.PreviewOnly)
            {
                _logger.ProgressInfo(
                    "Series Optimize preview completed. Checked {0} episodes; {1} had eligible releases; queued no downloads (minimum size saving {2}%).",
                    checkedCount,
                    grabbed,
                    message.MinimumSavingsPercent);
            }
            else
            {
                _logger.ProgressInfo(
                    "Series Optimize completed. Checked {0} imported episodes; queued {1} suitable releases (minimum size saving {2}%).",
                    checkedCount,
                    grabbed,
                    message.MinimumSavingsPercent);
            }
            }
            finally
            {
                OptimizationRunControl.End("series", runId);
            }
        }
    }
}
