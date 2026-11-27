using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Datastore;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Download;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Queue;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.IndexerSearch
{
    public class EpisodeSearchService : IExecute<EpisodeSearchCommand>,
                                        IExecute<MissingEpisodeSearchCommand>,
                                        IExecute<CutoffUnmetEpisodeSearchCommand>
    {
        private readonly ISearchForReleases _releaseSearchService;
        private readonly IProcessDownloadDecisions _processDownloadDecisions;
        private readonly IEpisodeService _episodeService;
        private readonly ISeriesService _seriesService;
        private readonly IEpisodeCutoffService _episodeCutoffService;
        private readonly IQueueService _queueService;
        private readonly Logger _logger;

        public EpisodeSearchService(ISearchForReleases releaseSearchService,
                                    IProcessDownloadDecisions processDownloadDecisions,
                                    IEpisodeService episodeService,
                                    ISeriesService seriesService,
                                    IEpisodeCutoffService episodeCutoffService,
                                    IQueueService queueService,
                                    Logger logger)
        {
            _releaseSearchService = releaseSearchService;
            _processDownloadDecisions = processDownloadDecisions;
            _episodeService = episodeService;
            _seriesService = seriesService;
            _episodeCutoffService = episodeCutoffService;
            _queueService = queueService;
            _logger = logger;
        }

        private async Task SearchForBulkEpisodes(List<Episode> episodes, bool monitoredOnly, bool userInvokedSearch)
        {
            _logger.ProgressInfo("Performing search for {0} episodes", episodes.Count);
            var downloadedCount = 0;
            var groups = new List<EpisodeSearchGroup>();

            foreach (var series in episodes.GroupBy(e => e.SeriesId))
            {
                foreach (var season in series.Select(e => e).GroupBy(e => e.SeasonNumber))
                {
                    groups.Add(new EpisodeSearchGroup
                    {
                        SeriesId = series.Key,
                        SeasonNumber = season.Key,
                        Episodes = season.ToList()
                    });
                }
            }

            foreach (var group in groups.OrderBy(g => g.Episodes.Min(e => e.LastSearchTime ?? DateTime.MinValue)))
            {
                List<DownloadDecision> decisions;

                var seriesId = group.SeriesId;
                var seasonNumber = group.SeasonNumber;
                var groupEpisodes = group.Episodes;

                if (groupEpisodes.Count > 1)
                {
                    try
                    {
                        decisions = await _releaseSearchService.SeasonSearch(seriesId, seasonNumber, groupEpisodes, monitoredOnly, userInvokedSearch, false);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Unable to search for episodes in season {0} of [{1}]", seasonNumber, seriesId);
                        continue;
                    }
                }
                else
                {
                    var episode = groupEpisodes.First();

                    try
                    {
                        decisions = await _releaseSearchService.EpisodeSearch(episode, userInvokedSearch, false);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Unable to search for episode: [{0}]", episode);
                        continue;
                    }
                }

                var processed = await _processDownloadDecisions.ProcessDecisions(decisions);

                downloadedCount += processed.Grabbed.Count;
            }

            _logger.ProgressInfo("Completed search for {0} episodes. {1} reports downloaded.", episodes.Count, downloadedCount);
        }

        private bool IsMonitored(bool episodeMonitored, bool seriesMonitored)
        {
            return episodeMonitored && seriesMonitored;
        }

        public void Execute(EpisodeSearchCommand message)
        {
            foreach (var episodeId in message.EpisodeIds)
            {
                var decisions = _releaseSearchService.EpisodeSearch(episodeId, message.Trigger == CommandTrigger.Manual, false).GetAwaiter().GetResult();
                var processed = _processDownloadDecisions.ProcessDecisions(decisions).GetAwaiter().GetResult();

                _logger.ProgressInfo("Episode search completed. {0} reports downloaded.", processed.Grabbed.Count);
            }
        }

        public void Execute(MissingEpisodeSearchCommand message)
        {
            var monitored = message.Monitored;
            var userInvoked = message.Trigger == CommandTrigger.Manual;
            var now = DateTime.UtcNow;
            List<Episode> episodes;

            if (message.SeriesId.HasValue)
            {
                var series = _seriesService.GetSeries(message.SeriesId.Value);
                episodes = _episodeService.GetEpisodeBySeries(message.SeriesId.Value)
                                          .Where(e => e.Monitored == monitored &&
                                                 ImdbEpisodeAvailability.CanSearchMissing(e, series, now, userInvoked))
                                          .ToList();
            }
            else
            {
                var pagingSpec = new PagingSpec<Episode>
                                 {
                                     Page = 1,
                                     PageSize = 1000000,
                                     SortDirection = SortDirection.Ascending,
                                     SortKey = "Id"
                                 };

                if (monitored)
                {
                    pagingSpec.FilterExpressions.Add(v => v.Monitored == true && v.Series.Monitored == true);
                }
                else
                {
                    pagingSpec.FilterExpressions.Add(v => v.Monitored == false || v.Series.Monitored == false);
                }

                if (message.SeriesIds?.Any() == true)
                {
                    pagingSpec.FilterExpressions.Add(e => message.SeriesIds.Contains(e.SeriesId));
                }

                if (message.QualityProfileIds?.Any() == true)
                {
                    pagingSpec.FilterExpressions.Add(e => message.QualityProfileIds.Contains(e.Series.QualityProfileId));
                }

                if (message.SeriesType?.Any() == true)
                {
                    pagingSpec.FilterExpressions.Add(e => message.SeriesType.Contains(e.Series.SeriesType));
                }

                if (message.AiredOnly)
                {
                    pagingSpec.FilterExpressions.Add(e => e.AirDateUtc != null);
                }

                var candidates = _episodeService.EpisodesWithoutFiles(pagingSpec, message.IncludeSpecials, message.SeriesTags).Records.ToList();

                // Joined paging may not hydrate Episode.Series. Resolve
                // identity from the Series manager, never from Movies/TVDb.
                var seriesById = candidates.Any(e => !e.AirDateUtc.HasValue)
                    ? _seriesService.GetAllSeries().ToDictionary(s => s.Id)
                    : new Dictionary<int, Series>();
                episodes = candidates.Where(e =>
                {
                    seriesById.TryGetValue(e.SeriesId, out var series);
                    return ImdbEpisodeAvailability.CanSearchMissing(e, series, now, userInvoked);
                }).ToList();
            }

            var queue = GetQueuedEpisodeIds();
            var missing = episodes.Where(e => !queue.Contains(e.Id) &&
                                               (message.IncludeSpecials || e.SeasonNumber > 0) &&
                                               (!message.AiredOnly || (e.AirDateUtc.HasValue && e.AirDateUtc.Value <= now)))
                                  .ToList();

            SearchForBulkEpisodes(missing, monitored, message.Trigger == CommandTrigger.Manual).GetAwaiter().GetResult();
        }

        public void Execute(CutoffUnmetEpisodeSearchCommand message)
        {
            var monitored = message.Monitored;

            var pagingSpec = new PagingSpec<Episode>
                             {
                                 Page = 1,
                                 PageSize = 100000,
                                 SortDirection = SortDirection.Ascending,
                                 SortKey = "Id"
                             };

            if (message.SeriesId.HasValue)
            {
                var seriesId = message.SeriesId.Value;
                pagingSpec.FilterExpressions.Add(v => v.SeriesId == seriesId);
            }

            if (monitored)
            {
                pagingSpec.FilterExpressions.Add(v => v.Monitored == true && v.Series.Monitored == true);
            }
            else
            {
                pagingSpec.FilterExpressions.Add(v => v.Monitored == false || v.Series.Monitored == false);
            }

            if (message.SeriesIds?.Any() == true)
            {
                pagingSpec.FilterExpressions.Add(e => message.SeriesIds.Contains(e.SeriesId));
            }

            if (message.QualityProfileIds?.Any() == true)
            {
                pagingSpec.FilterExpressions.Add(e => message.QualityProfileIds.Contains(e.Series.QualityProfileId));
            }

            if (message.SeriesType?.Any() == true)
            {
                pagingSpec.FilterExpressions.Add(e => message.SeriesType.Contains(e.Series.SeriesType));
            }

            var episodes = _episodeCutoffService.EpisodesWhereCutoffUnmet(pagingSpec, message.SeriesTags, message.Quality).Records.ToList();
            var queue = GetQueuedEpisodeIds();
            var cutoffUnmet = episodes.Where(e => !queue.Contains(e.Id)).ToList();

            SearchForBulkEpisodes(cutoffUnmet, monitored, message.Trigger == CommandTrigger.Manual).GetAwaiter().GetResult();
        }

        private List<int> GetQueuedEpisodeIds()
        {
            return _queueService.GetQueue()
                .Where(q => q.Episodes.Any())
                .SelectMany(q => q.Episodes.Select(e => e.Id))
                .ToList();
        }
    }
}
