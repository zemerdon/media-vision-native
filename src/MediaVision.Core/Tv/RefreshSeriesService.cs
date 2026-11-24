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
        private readonly ISeriesMetadataOwnershipConversionService _conversion;
        private readonly ISeriesProviderMissingEvidenceStore _missingEvidence;
        private readonly ITvdbSeriesSearch _tvdbSearch;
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
                                    ISeriesMetadataOwnershipConversionService conversion,
                                    ISeriesProviderMissingEvidenceStore missingEvidence,
                                    ITvdbSeriesSearch tvdbSearch,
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
            _conversion = conversion;
            _missingEvidence = missingEvidence;
            _tvdbSearch = tvdbSearch;
            _logger = logger;
        }

        private Series RefreshSeriesInfo(int seriesId)
        {
            // Get the series before updating, that way any changes made to the series after the refresh started,
            // but before this series was refreshed won't be lost.
            var series = _seriesService.GetSeries(seriesId);

            _logger.ProgressInfo("Updating {0}", series.Title);

            var preferences = _metadataPreferences.Get() ?? new SeriesMetadataPreferences();
            var imdbId = Parser.Parser.NormalizeImdbId(series.ImdbId);
            var hasTvdbId = series.TvdbId > 0;
            if (imdbId == null && !hasTvdbId)
            {
                _logger.Warn(
                    "Series '{0}' has neither a valid IMDb nor TVDb identity; metadata refresh and rescan skipped without changing episodes or files.",
                    series.Title);
                return null;
            }

            // The parent can refresh through whichever saved provider ID
            // exists. A missing ID for the configured owner does NOT authorize
            // changing the owner or importing the alternate episode schedule.
            // Fallback is only for a truly missing ID, never provider outages,
            // a 404 or an operator-disabled source.
            var lookupSource = series.MetadataSource;
            var alternateParentLookup = false;
            if (lookupSource == SeriesMetadataSource.Imdb && imdbId == null && hasTvdbId)
            {
                lookupSource = SeriesMetadataSource.Tvdb;
                alternateParentLookup = true;
            }
            else if (lookupSource == SeriesMetadataSource.Tvdb && !hasTvdbId && imdbId != null)
            {
                lookupSource = SeriesMetadataSource.Imdb;
                alternateParentLookup = true;
            }

            if (alternateParentLookup && !preferences.FallbackEnabled)
            {
                _logger.Warn(
                    "Series '{0}' has a valid alternate provider ID, but Series metadata fallback is disabled; no metadata or episodes were modified.",
                    series.Title);
                return null;
            }

            if ((lookupSource == SeriesMetadataSource.Imdb && !preferences.ImdbEnabled) ||
                (lookupSource == SeriesMetadataSource.Tvdb && !preferences.TvdbEnabled))
            {
                _logger.Warn(
                    "Metadata provider {0} is disabled for Series {1}; local record and episode data preserved.",
                    lookupSource,
                    series.Title);
                return null;
            }

            Series seriesInfo;
            List<Episode> episodes;

            Tuple<Series, List<Episode>> tuple;
            try
            {
                if (alternateParentLookup)
                {
                    var lookupSeries = series.JsonClone();
                    lookupSeries.MetadataSource = lookupSource;
                    tuple = _metadataProviderFactory.GetProvider(lookupSource).GetSeriesInfo(lookupSeries);
                }
                else
                {
                    tuple = _metadataProviderFactory.GetProvider(series).GetSeriesInfo(series);
                }

                if (lookupSource == SeriesMetadataSource.Tvdb)
                {
                    // Only a successful TVDb lookup clears earlier missing
                    // evidence; an IMDb response does not verify TVDb status.
                    _missingEvidence.Clear(seriesId);
                }
            }
            catch (SeriesNotFoundException) when (
                series.MetadataSource == SeriesMetadataSource.Tvdb &&
                preferences.FallbackEnabled && preferences.ImdbEnabled)
            {
                return TryRecoverMissingTvdbOwner(series);
            }

            seriesInfo = tuple.Item1;
            episodes = tuple.Item2;

            // Alternate provider data must corroborate the exact saved
            // canonical parent ID. Never use a different Series and never
            // silently change either the metadata owner or the saved IDs.
            if (alternateParentLookup &&
                ((lookupSource == SeriesMetadataSource.Tvdb && seriesInfo.TvdbId != series.TvdbId) ||
                 (lookupSource == SeriesMetadataSource.Imdb &&
                  !string.Equals(
                      Parser.Parser.NormalizeImdbId(seriesInfo.ImdbId),
                      imdbId,
                      StringComparison.OrdinalIgnoreCase))))
            {
                _logger.Warn(
                    "Alternate metadata lookup for Series '{0}' returned a conflicting parent identity; Series and episodes preserved.",
                    series.Title);
                return null;
            }

            if (!alternateParentLookup &&
                series.MetadataSource == SeriesMetadataSource.Imdb &&
                imdbId != null &&
                Parser.Parser.NormalizeImdbId(seriesInfo.ImdbId) != imdbId)
            {
                _logger.Warn(
                    "IMDb metadata lookup for Series '{0}' returned a different or missing parent identity; Series and episodes preserved.",
                    series.Title);
                return null;
            }

            // A legitimate Series provider identity permits the parent
            // metadata refresh independently of episode crosswalk coverage.
            // An incomplete or conflicting episode inventory cannot authorize
            // changing any unverified episode ID, numbering, monitor or file.
            // Preserve existing seasons as well if that episode inventory is
            // not safe to use as the canonical season schedule.
            var unsafeEpisodeCoverage = alternateParentLookup;
            if (!alternateParentLookup)
            {
                try
                {
                    _refreshEpisodeService.ValidateEpisodeCoverage(series, episodes);
                }
                catch (InvalidOperationException e)
                {
                    unsafeEpisodeCoverage = true;
                    _logger.Info(
                        "Series '{0}' has unverified episode coverage: {1}. Continuing verified parent metadata refresh; unsafe episode and season changes will be skipped.",
                        series.Title,
                        e.Message);
                }
            }
            else
            {
                _logger.Info(
                    "Series '{0}' parent refreshed using its existing {1} ID because the configured source ID is absent; provider ownership and episode/season identities remain unchanged.",
                    series.Title,
                    lookupSource);
            }

            if (!alternateParentLookup &&
                series.MetadataSource == SeriesMetadataSource.Tvdb &&
                seriesInfo.TvdbId > 0 && series.TvdbId != seriesInfo.TvdbId)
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

            // An incomplete TVDb response must not erase a saved IMDb ID.
            // An alternate parent lookup must not silently assign an
            // unverified cross-provider ID either.
            if (!alternateParentLookup && !string.IsNullOrWhiteSpace(seriesInfo.ImdbId))
            {
                series.ImdbId = seriesInfo.ImdbId;
            }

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

            if (!unsafeEpisodeCoverage)
            {
                series.Seasons = UpdateSeasons(series, seriesInfo);
            }

            _seriesService.UpdateSeries(series, publishUpdatedEvent: false);
            if (!unsafeEpisodeCoverage)
            {
                _refreshEpisodeService.RefreshEpisodeInfo(series, episodes);
            }
            else if (!alternateParentLookup && series.MetadataSource == SeriesMetadataSource.Imdb)
            {
                _refreshEpisodeService.RefreshVerifiedEpisodeInfo(series, episodes);
            }

            _logger.Debug("Finished series refresh for {0}", series.Title);
            _eventAggregator.PublishEvent(new SeriesUpdatedEvent(series));

            return series;
        }

        private Series TryRecoverMissingTvdbOwner(Series series)
        {
            // One 404 says nothing about permanent TVDb removal. Even a
            // repeated 404 is insufficient unless the *separate* search by
            // saved IMDb identity successfully returns no TVDb candidate.
            // Never interpret a provider outage or ambiguous replacement
            // as delisting, and never infer an IMDb identity from a title.
            var imdbId = Parser.Parser.NormalizeImdbId(series.ImdbId);
            if (imdbId == null || series.TvdbId <= 0)
            {
                throw new SeriesNotFoundException(series.TvdbId);
            }

            var preview = _conversion.Preview(series.Id, SeriesMetadataSource.Imdb);
            if (!preview.CanConvert || string.IsNullOrWhiteSpace(preview.VerificationToken) ||
                preview.ImdbId != imdbId ||
                preview.TvdbId != series.TvdbId)
            {
                throw new SeriesNotFoundException(series.TvdbId);
            }

            var candidates = _tvdbSearch.SearchForNewSeriesByImdbId(imdbId);
            if (candidates == null || candidates.Any(candidate =>
                    candidate != null && candidate.TvdbId > 0))
            {
                // No successful empty response, or a TVDb record now
                // exists under either the same or a new canonical ID.
                // Keep the old record until the identity is reviewed.
                _missingEvidence.Clear(series.Id);
                throw new SeriesNotFoundException(series.TvdbId);
            }

            if (!_missingEvidence.ObserveVerifiedMissing(series.Id, series.TvdbId, imdbId))
            {
                _logger.Warn(
                    "TVDb no longer returns Series {0} ({1}). Verified IMDb backup {2} is available, but ownership remains TVDb until three independent missing checks span 48 hours.",
                    series.Title,
                    series.TvdbId,
                    imdbId);
                throw new SeriesNotFoundException(series.TvdbId);
            }

            // Convert() re-validates fresh IMDb evidence and atomically
            // checks every episode/file-monitoring snapshot. It changes
            // only the parent metadata source, never episode IDs or files.
            var recovered = _conversion.Convert(
                series.Id, SeriesMetadataSource.Imdb, preview.VerificationToken);
            _missingEvidence.Clear(series.Id);
            _logger.Warn(
                "TVDb Series {0} ({1}) remained absent across verified checks. Switched verified parent metadata ownership to IMDb {2}; existing Series episodes, monitored state, quality and linked files preserved.",
                recovered.Title,
                recovered.TvdbId,
                recovered.ImdbId);
            return recovered;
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
                        if (series == null)
                        {
                            continue;
                        }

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
                            if (seriesLocal == null)
                            {
                                continue;
                            }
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
