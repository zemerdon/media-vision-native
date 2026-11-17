using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Configuration;
using MediaVision.Core.Exceptions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Tv.Commands;
using MediaVision.Core.Tv.Events;
using NLog;

namespace MediaVision.Core.Tv
{
    public class RefreshSeriesService : IExecute<RefreshSeriesCommand>
    {
        private readonly ISeriesMetadataProviderFactory _metadataProviderFactory;
        private readonly ISeriesMetadataPreferencesService _metadataPreferences;
        private readonly ISeriesService _seriesService;
        private readonly IRefreshEpisodeService _refreshEpisodeService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IDiskScanService _diskScanService;
        private readonly ICheckIfSeriesShouldBeRefreshed _checkIfSeriesShouldBeRefreshed;
        private readonly IConfigService _configService;
        private readonly ICommandResultReporter _commandResultReporter;
        private readonly Logger _logger;

        public RefreshSeriesService(ISeriesMetadataProviderFactory metadataProviderFactory,
                                    ISeriesMetadataPreferencesService metadataPreferences,
                                    ISeriesService seriesService,
                                    IRefreshEpisodeService refreshEpisodeService,
                                    IEventAggregator eventAggregator,
                                    IDiskScanService diskScanService,
                                    ICheckIfSeriesShouldBeRefreshed checkIfSeriesShouldBeRefreshed,
                                    IConfigService configService,
                                    ICommandResultReporter commandResultReporter,
                                    Logger logger)
        {
            _metadataProviderFactory = metadataProviderFactory;
            _metadataPreferences = metadataPreferences;
            _seriesService = seriesService;
            _refreshEpisodeService = refreshEpisodeService;
            _eventAggregator = eventAggregator;
            _diskScanService = diskScanService;
            _checkIfSeriesShouldBeRefreshed = checkIfSeriesShouldBeRefreshed;
            _configService = configService;
            _commandResultReporter = commandResultReporter;
            _logger = logger;
        }

        private Series RefreshSeriesInfo(int seriesId)
        {
            // Get the series before updating, that way any changes made to the series after the refresh started,
            // but before this series was refreshed won't be lost.
            var series = _seriesService.GetSeries(seriesId);

            _logger.ProgressInfo("Updating {0}", series.Title);

            var preferences = _metadataPreferences.Get() ?? new SeriesMetadataPreferences();
            if ((series.MetadataSource == SeriesMetadataSource.Imdb && !preferences.ImdbEnabled) ||
                (series.MetadataSource == SeriesMetadataSource.Tvdb && !preferences.TvdbEnabled))
            {
                _logger.Warn("Metadata provider {0} is disabled for Series {1}; local record and episode data preserved.", series.MetadataSource, series.Title);
                return series;
            }

            Series seriesInfo;
            List<Episode> episodes;

            var tuple = _metadataProviderFactory.GetProvider(series).GetSeriesInfo(series);
            seriesInfo = tuple.Item1;
            episodes = tuple.Item2;

            // Validate before updating even the Series metadata/season rows.
            // This protects legacy episode IDs and file links after an
            // explicit TVDB-to-IMDb identity conversion.
            _refreshEpisodeService.ValidateEpisodeCoverage(series, episodes);

            if (series.MetadataSource == SeriesMetadataSource.Tvdb && seriesInfo.TvdbId > 0 && series.TvdbId != seriesInfo.TvdbId)
            {
                _logger.Warn("Series '{0}' (tvdbid {1}) was replaced with '{2}' (tvdbid {3}), because the original was a duplicate.", series.Title, series.TvdbId, seriesInfo.Title, seriesInfo.TvdbId);
                series.TvdbId = seriesInfo.TvdbId;
            }

            series.Title = seriesInfo.Title;
            series.Year = seriesInfo.Year;
            series.TitleSlug = seriesInfo.TitleSlug;
            series.TvRageId = seriesInfo.TvRageId;
            series.TvMazeId = seriesInfo.TvMazeId;
            series.TmdbId = seriesInfo.TmdbId;
            series.ImdbId = seriesInfo.ImdbId;
            series.MalIds = seriesInfo.MalIds;
            series.AniListIds = seriesInfo.AniListIds;
            series.AirTime = seriesInfo.AirTime;
            series.Overview = seriesInfo.Overview;
            series.OriginalLanguage = seriesInfo.OriginalLanguage;
            series.Status = seriesInfo.Status;
            series.CleanTitle = seriesInfo.CleanTitle;
            series.SortTitle = seriesInfo.SortTitle;
            series.LastInfoSync = DateTime.UtcNow;
            series.Runtime = seriesInfo.Runtime;
            series.Images = seriesInfo.Images;
            series.Network = seriesInfo.Network;
            series.FirstAired = seriesInfo.FirstAired;
            series.LastAired = seriesInfo.LastAired;
            series.Ratings = seriesInfo.Ratings;
            series.Actors = seriesInfo.Actors;
            series.Genres = seriesInfo.Genres;
            series.Certification = seriesInfo.Certification;
            series.OriginalCountry = seriesInfo.OriginalCountry;

            try
            {
                series.Path = new DirectoryInfo(series.Path).FullName;
                series.Path = series.Path.GetActualCasing();
            }
            catch (Exception e)
            {
                _logger.Warn(e, "Couldn't update series path for " + series.Path);
            }

            series.Seasons = UpdateSeasons(series, seriesInfo);

            _seriesService.UpdateSeries(series, publishUpdatedEvent: false);
            _refreshEpisodeService.RefreshEpisodeInfo(series, episodes);

            _logger.Debug("Finished series refresh for {0}", series.Title);
            _eventAggregator.PublishEvent(new SeriesUpdatedEvent(series));

            return series;
        }

        private List<Season> UpdateSeasons(Series series, Series seriesInfo)
        {
            var seasons = seriesInfo.Seasons.DistinctBy(s => s.SeasonNumber).ToList();

            if (series.MetadataSource == SeriesMetadataSource.Imdb && series.TvdbId > 0)
            {
                // IMDb episode coverage can exclude TVDB-only specials,
                // missing seasons and local numbering. Retain those season
                // rows and their monitor state while safely merging metadata.
                var remoteSeasons = seasons.Select(season => season.SeasonNumber).ToHashSet();
                seasons.AddRange(series.Seasons.Where(season => !remoteSeasons.Contains(season.SeasonNumber)));
            }

            foreach (var season in seasons)
            {
                var existingSeason = series.Seasons.FirstOrDefault(s => s.SeasonNumber == season.SeasonNumber);

                if (existingSeason == null)
                {
                    if (season.SeasonNumber == 0)
                    {
                        _logger.Debug("Ignoring season 0 for series [{0}] {1} by default", series.TvdbId, series.Title);
                        season.Monitored = false;
                        continue;
                    }

                    var monitorNewSeasons = series.MonitorNewItems == NewItemMonitorTypes.All;

                    _logger.Debug("New season ({0}) for series: [{1}] {2}, setting monitored to {3}", season.SeasonNumber, series.TvdbId, series.Title, monitorNewSeasons.ToString().ToLowerInvariant());
                    season.Monitored = monitorNewSeasons;
                }
                else
                {
                    season.Monitored = existingSeason.Monitored;
                }
            }

            return seasons;
        }

        private void RescanSeries(Series series, bool isNew, CommandTrigger trigger)
        {
            var rescanAfterRefresh = _configService.RescanAfterRefresh;

            if (isNew)
            {
                _logger.Trace("Forcing rescan of {0}. Reason: New series", series);
            }
            else if (rescanAfterRefresh == RescanAfterRefreshType.Never)
            {
                _logger.Trace("Skipping rescan of {0}. Reason: never rescan after refresh", series);
                _eventAggregator.PublishEvent(new SeriesScanSkippedEvent(series, SeriesScanSkippedReason.NeverRescanAfterRefresh));

                return;
            }
            else if (rescanAfterRefresh == RescanAfterRefreshType.AfterManual && trigger != CommandTrigger.Manual)
            {
                _logger.Trace("Skipping rescan of {0}. Reason: not after automatic scans", series);
                _eventAggregator.PublishEvent(new SeriesScanSkippedEvent(series, SeriesScanSkippedReason.RescanAfterManualRefreshOnly));

                return;
            }

            try
            {
                _diskScanService.Scan(series);
            }
            catch (Exception e)
            {
                _logger.Error(e, "Couldn't rescan series {0}", series);
            }
        }

        private void UpdateTags(Series series)
        {
            var tagsUpdated = _seriesService.UpdateAutoTaggingTags(series);

            if (tagsUpdated)
            {
                _seriesService.UpdateSeries(series);
            }
        }

        public void Execute(RefreshSeriesCommand message)
        {
            var trigger = message.Trigger;
            var isNew = message.IsNewSeries;
            _eventAggregator.PublishEvent(new SeriesRefreshStartingEvent(trigger == CommandTrigger.Manual));

            if (message.SeriesIds.Any())
            {
                foreach (var seriesId in message.SeriesIds)
                {
                    var series = _seriesService.GetSeries(seriesId);

                    try
                    {
                        series = RefreshSeriesInfo(seriesId);
                        UpdateTags(series);
                        RescanSeries(series, isNew, trigger);
                    }
                    catch (ImdbEpisodeIdentityConflictException e)
                    {
                        _logger.Warn(
                            "Skipped unsafe IMDb episode refresh for Series '{0}': {1}",
                            series.Title,
                            e.Message);
                        _commandResultReporter.Report(CommandResult.Indeterminate);
                    }
                    catch (ImdbSeriesNotFoundException e)
                    {
                        _logger.Error("Cannot refresh Series '{0}' (ID {1}): {2}. Verify the IMDb title identity and the configured Series metadata index; existing Series and episode/file data were preserved.", series.Title, series.Id, e.Message);
                        _commandResultReporter.Report(CommandResult.Indeterminate);
                    }
                    catch (SeriesNotFoundException)
                    {
                        _logger.Error("Series '{0}' was not found by metadata provider '{1}'. Existing local series data was preserved.", series.Title, series.MetadataSource);

                        // Mark the result as indeterminate so it's not marked as a full success,
                        // but we can still process other series if needed.
                        _commandResultReporter.Report(CommandResult.Indeterminate);
                    }
                    catch (Exception e)
                    {
                        _logger.Error(e, "Couldn't refresh info for {0}", series);
                        UpdateTags(series);
                        RescanSeries(series, isNew, trigger);

                        // Mark the result as indeterminate so it's not marked as a full success,
                        // but we can still process other series if needed.
                        _commandResultReporter.Report(CommandResult.Indeterminate);
                    }
                }
            }
            else
            {
                var allSeries = _seriesService.GetAllSeries().OrderBy(c => c.SortTitle).ToList();
                var identityConflicts = new List<Series>();

                foreach (var series in allSeries)
                {
                    var seriesLocal = series;
                    if (trigger == CommandTrigger.Manual || _checkIfSeriesShouldBeRefreshed.ShouldRefresh(seriesLocal))
                    {
                        try
                        {
                            seriesLocal = RefreshSeriesInfo(seriesLocal.Id);
                        }
                        catch (ImdbEpisodeIdentityConflictException e)
                        {
                            // Keep a full per-Series diagnostic but avoid 78
                            // separate System Events for one bulk refresh.
                            _logger.Debug(
                                "Skipped unsafe IMDb episode refresh for Series '{0}' (ID {1}): {2}",
                                seriesLocal.Title,
                                seriesLocal.Id,
                                e.Message);
                            identityConflicts.Add(seriesLocal);
                            _commandResultReporter.Report(CommandResult.Indeterminate);
                            continue;
                        }
                        catch (ImdbSeriesNotFoundException e)
                        {
                            _logger.Error("Cannot refresh Series '{0}' (ID {1}): {2}. Verify the IMDb title identity and the configured Series metadata index; existing Series and episode/file data were preserved.", seriesLocal.Title, seriesLocal.Id, e.Message);
                            _commandResultReporter.Report(CommandResult.Indeterminate);
                            continue;
                        }
                        catch (SeriesNotFoundException)
                        {
                            _logger.Error("Series '{0}' was not found by metadata provider '{1}'. Existing local series data was preserved.", seriesLocal.Title, seriesLocal.MetadataSource);
                            continue;
                        }
                        catch (Exception e)
                        {
                            _logger.Error(e, "Couldn't refresh info for {0}", seriesLocal);
                        }

                        UpdateTags(series);
                        RescanSeries(seriesLocal, false, trigger);
                    }
                    else
                    {
                        _logger.Info("Skipping refresh of series: {0}", seriesLocal.Title);
                        UpdateTags(series);
                        RescanSeries(seriesLocal, false, trigger);
                    }
                }

                if (identityConflicts.Count > 0)
                {
                    var examples = string.Join(
                        "; ",
                        identityConflicts.Take(5).Select(series => $"{series.Title} (ID {series.Id})"));
                    var remaining = identityConflicts.Count > 5 ? $"; and {identityConflicts.Count - 5} more" : string.Empty;
                    _logger.Warn(
                        "Skipped unsafe IMDb episode refresh for {0} Series with unverifiable IMDb/TVDB episode identities. Original episodes, monitoring and file links were preserved. Examples: {1}{2}. See debug diagnostics for every Series; verified identity mapping is required.",
                        identityConflicts.Count,
                        examples,
                        remaining);
                }
            }

            _eventAggregator.PublishEvent(new SeriesRefreshCompleteEvent());
        }
    }
}
