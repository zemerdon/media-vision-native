using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Extensions;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Tv.Events;
using NLog;

namespace MediaVision.Core.Tv
{
    public interface IRefreshEpisodeService
    {
        void RefreshEpisodeInfo(Series series, IEnumerable<Episode> remoteEpisodes);
        void RefreshVerifiedEpisodeInfo(Series series, IEnumerable<Episode> remoteEpisodes);
        void ValidateEpisodeCoverage(Series series, IEnumerable<Episode> remoteEpisodes);
    }

    public class RefreshEpisodeService : IRefreshEpisodeService
    {
        private readonly IEpisodeService _episodeService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public RefreshEpisodeService(IEpisodeService episodeService, IEventAggregator eventAggregator, Logger logger)
        {
            _episodeService = episodeService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public void ValidateEpisodeCoverage(Series series, IEnumerable<Episode> remoteEpisodes)
        {
            // Both provider IDs indicate an established external mapping.
            // A partial response from either provider must never delete local
            // episodes or linked files after an explicit source conversion.
            if (string.IsNullOrWhiteSpace(series.ImdbId) ||
                (series.TvdbId <= 0 && series.MetadataSource != MetadataSource.SeriesMetadataSource.Imdb))
            {
                return;
            }

            var existing = _episodeService.GetEpisodeBySeries(series.Id);
            if (existing.Count == 0)
            {
                return;
            }

            var incoming = remoteEpisodes.ToList();

            // A provisional IMDb supplement (including a TVDb-only row)
            // cannot use identical SxxEyy numbering to overwrite a row
            // already carrying a canonical IMDb episode identity.
            if (series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb &&
                incoming.Any(remote =>
                    !IsCanonicalImdbEpisodeId(remote.ForeignId) &&
                    existing.Any(local =>
                        IsCanonicalImdbEpisodeId(local.ForeignId) &&
                        local.SeasonNumber == remote.SeasonNumber &&
                        local.EpisodeNumber == remote.EpisodeNumber)))
            {
                throw new ImdbEpisodeIdentityConflictException(
                    "Provisional episode data without an IMDb ID conflicts with a known IMDb episode slot; original episode metadata and files were preserved.");
            }

            if (incoming.Where(e => IsCanonicalImdbEpisodeId(e.ForeignId))
                .GroupBy(e => e.ForeignId, StringComparer.OrdinalIgnoreCase)
                .Any(group => group.Count() > 1))
            {
                throw new ImdbEpisodeIdentityConflictException(
                    "IMDb provider returned a repeated episode ID; no unsafe episode updates were applied.");
            }

            var keys = incoming.Select(e => (e.SeasonNumber, e.EpisodeNumber)).ToList();
            if (keys.Distinct().Count() != keys.Count)
            {
                throw new InvalidOperationException("IMDb episode data has duplicate numbering; existing Series state was preserved.");
            }

            // An imported TVDB episode ID and an IMDb title ID are distinct
            // identities, even when their season/episode numbers happen to
            // match. IMDb's TSV dataset has no air dates and often follows a
            // different season layout (for example long-running anime).
            // Never overwrite trusted TVDB episode metadata, add thousands of
            // misleading IMDb-numbered episodes, or remap linked files before
            // a verified per-episode provider mapping has been established.
            var imdbNumbered = incoming.Any(e => e.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true);

            // Supplement-only TVDb episode rows carry a provider-scoped
            // provisional foreign ID; they are not imported legacy rows
            // whose IMDb crosswalk is unresolved.
            var legacyTvdbEpisodes = existing.Count(e => e.TvdbId > 0 &&
                !string.Equals(
                    e.ForeignId,
                    $"tvdb:{e.TvdbId}",
                    StringComparison.OrdinalIgnoreCase));

            // Only a one-to-one, previously stored IMDb episode ID provides
            // evidence for matching TVDB-linked rows to IMDb episodes.
            // Matching numbers or titles alone do not establish identity.
            var verifiedCrosswalk = incoming.Count > 0 &&
                incoming.All(remote => remote.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true &&
                    existing.Count(local => string.Equals(local.ForeignId, remote.ForeignId, StringComparison.OrdinalIgnoreCase)) == 1) &&
                incoming.Select(remote => remote.ForeignId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == incoming.Count &&
                existing.Where(local => local.TvdbId > 0).All(local =>
                    incoming.Count(remote => string.Equals(remote.ForeignId, local.ForeignId, StringComparison.OrdinalIgnoreCase)) == 1);

            // A fully verified per-ID crosswalk takes precedence over the
            // episode number: IMDb and TVDB can number the same episode
            // differently. Check numeric conflicts ONLY when such an
            // identity crosswalk is absent.
            if (series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb &&
                imdbNumbered &&
                !verifiedCrosswalk)
            {
                var knownImdbEpisodes = existing
                    .Where(e => IsCanonicalImdbEpisodeId(e.ForeignId)).ToList();
                if (knownImdbEpisodes.GroupBy(e => (e.SeasonNumber, e.EpisodeNumber))
                    .Any(group => group.Count() != 1))
                {
                    throw new ImdbEpisodeIdentityConflictException(
                        "Multiple saved IMDb episodes occupy the same season/episode slot; original episode identities and files were preserved.");
                }

                var existingImdbByNumber = knownImdbEpisodes
                    .ToDictionary(e => (e.SeasonNumber, e.EpisodeNumber));

                foreach (var candidate in incoming.Where(e =>
                             e.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true))
                {
                    if (existingImdbByNumber.TryGetValue((candidate.SeasonNumber, candidate.EpisodeNumber), out var local) &&
                        !string.Equals(local.ForeignId, candidate.ForeignId, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new ImdbEpisodeIdentityConflictException(
                            $"IMDb episode identity conflicts with the current season/episode numbering for Series '{series.Title}'. " +
                            "Existing episodes and file links were preserved; manual identity verification is required.");
                    }
                }
            }

            if (series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb &&
                imdbNumbered &&
                legacyTvdbEpisodes > 0 &&
                !verifiedCrosswalk)
            {
                throw new ImdbEpisodeIdentityConflictException(
                    $"IMDb episode identities cannot be matched safely with {legacyTvdbEpisodes} imported TVDB episode IDs. " +
                    "Existing episodes, air dates, monitoring, and file links were preserved; no episode changes were applied. " +
                    "A verified IMDb/TVDB episode mapping is required before converting episode numbering.");
            }

            if (series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb)
            {
                // When IMDb eventually supplies an ID for an already
                // monitored provisional episode, an exact episode title
                // and slot are mandatory. Otherwise keep the original
                // monitored/file-linked TVDb row untouched.
                var provisional = existing
                    .Where(row => row.TvdbId > 0 &&
                        string.Equals(
                            row.ForeignId,
                            $"tvdb:{row.TvdbId}",
                            StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var candidate in incoming.Where(row =>
                             row.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true))
                {
                    var match = provisional.FirstOrDefault(row =>
                        row.SeasonNumber == candidate.SeasonNumber &&
                        row.EpisodeNumber == candidate.EpisodeNumber);
                    if (match != null &&
                        (string.IsNullOrWhiteSpace(candidate.Title) ||
                         string.IsNullOrWhiteSpace(match.Title) ||
                         Parser.Parser.CleanSeriesTitle(candidate.Title) !=
                         Parser.Parser.CleanSeriesTitle(match.Title)))
                    {
                        throw new ImdbEpisodeIdentityConflictException(
                            $"IMDb episode title conflicts with the verified TVDb schedule for " +
                            $"Series '{series.Title}' S{match.SeasonNumber:00}E{match.EpisodeNumber:00}. " +
                            "Monitoring and file links were preserved; review the identities.");
                    }
                }
            }

            var incomingKeys = keys.ToHashSet();
            var uncovered = existing.Count(e => !incomingKeys.Contains((e.SeasonNumber, e.EpisodeNumber)));
            if (uncovered > 0)
            {
                if (series.MetadataSource != MetadataSource.SeriesMetadataSource.Imdb)
                {
                    // Pre-conversion TVDB rows must never be replaced by a
                    // partial provider result.
                    throw new InvalidOperationException("IMDb episode coverage is incomplete for a converted Series; existing episodes and file links were preserved.");
                }

                // An already converted IMDb Series can still be refreshed
                // safely. Uncovered local rows (including season-zero specials)
                // are retained by RefreshEpisodeInfo below.
                _logger.Info(
                    "Series IMDb episode coverage is partial: {0} existing rows not present in {1} incoming rows; refreshing covered episodes only, preserving unmatched rows and file links.",
                    uncovered,
                    incoming.Count);
            }
        }

        private static bool IsCanonicalImdbEpisodeId(string imdbId)
        {
            return !string.IsNullOrWhiteSpace(imdbId) &&
                Regex.IsMatch(
                    imdbId,
                    @"^tt[0-9]{7,12}$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public void RefreshVerifiedEpisodeInfo(Series series, IEnumerable<Episode> remoteEpisodes)
        {
            // A parent Series refresh must not be held hostage by unverified
            // imported TVDb episode identities. If the full inventory failed
            // identity validation, update ONLY existing rows whose distinct
            // IMDb episode IDs exactly agree with the provider. Do not infer
            // a crosswalk from SxxEyy, insert episodes, or change linked files.
            if (series.MetadataSource != MetadataSource.SeriesMetadataSource.Imdb)
            {
                return;
            }

            var locals = _episodeService.GetEpisodeBySeries(series.Id);
            var localIds = locals
                .Where(episode => IsCanonicalImdbEpisodeId(episode.ForeignId))
                .GroupBy(episode => episode.ForeignId, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);
            var remote = remoteEpisodes.ToList();
            var verified = remote
                .Where(episode => IsCanonicalImdbEpisodeId(episode.ForeignId))
                .GroupBy(episode => episode.ForeignId, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .Select(group => group.Single())
                .Where(episode => localIds.ContainsKey(episode.ForeignId))
                .Where(episode =>
                {
                    var local = localIds[episode.ForeignId];

                    // The ordinary episode refresh matches ForeignId with
                    // exact string equality before falling back to SxxEyy.
                    // A case-only difference must not accidentally update
                    // a different local row through that numbering fallback.
                    if (!string.Equals(local.ForeignId, episode.ForeignId, StringComparison.Ordinal) ||
                        locals.Count(other => other.SeasonNumber == local.SeasonNumber &&
                            other.EpisodeNumber == local.EpisodeNumber) != 1)
                    {
                        return false;
                    }

                    // Linked media filenames and episode numbering are
                    // part of the existing user's library evidence. Never
                    // let a partial provider response renumber a file-linked
                    // episode, even when its IMDb ID is the same.
                    if (local.EpisodeFileId > 0 &&
                        (local.SeasonNumber != episode.SeasonNumber ||
                         local.EpisodeNumber != episode.EpisodeNumber))
                    {
                        return false;
                    }

                    // IMDb-only rows without files can legitimately be
                    // renumbered by their own provider, but only when the
                    // destination slot is unoccupied. Imported TVDb episode
                    // numbering is preserved by the ordinary refresh.
                    return local.TvdbId > 0 ||
                        (local.SeasonNumber == episode.SeasonNumber &&
                         local.EpisodeNumber == episode.EpisodeNumber) ||
                        !locals.Any(other => other.Id != local.Id &&
                            other.SeasonNumber == episode.SeasonNumber &&
                            other.EpisodeNumber == episode.EpisodeNumber);
                })
                .ToList();

            if (verified.Count == 0)
            {
                _logger.Info(
                    "Series {0} parent metadata refreshed; no uniquely identified existing IMDb episodes could be refreshed. Original episode rows and file links were preserved.",
                    series.Title);
                return;
            }

            _logger.Info(
                "Series {0} parent metadata refreshed; updating {1} existing episodes by exact IMDb episode ID and preserving {2} provider rows without a safe existing identity.",
                series.Title,
                verified.Count,
                remote.Count - verified.Count);
            RefreshEpisodeInfo(series, verified);
        }

        public void RefreshEpisodeInfo(Series series, IEnumerable<Episode> remoteEpisodes)
        {
            _logger.Info("Starting episode info refresh for: {0}", series);
            var successCount = 0;
            var failCount = 0;

            var existingEpisodes = _episodeService.GetEpisodeBySeries(series.Id);
            var seasons = series.Seasons;
            var hasExisting = existingEpisodes.Any();

            var updateList = new List<Episode>();
            var newList = new List<Episode>();
            var dupeFreeRemoteEpisodes = remoteEpisodes.DistinctBy(m => new { m.SeasonNumber, m.EpisodeNumber }).ToList();

            if (series.SeriesType == SeriesTypes.Anime)
            {
                dupeFreeRemoteEpisodes = MapAbsoluteEpisodeNumbers(dupeFreeRemoteEpisodes);
            }

            var orderedEpisodes = OrderEpisodes(series, dupeFreeRemoteEpisodes).ToList();
            var episodesPerSeason = orderedEpisodes.GroupBy(s => s.SeasonNumber).ToDictionary(g => g.Key, g => g.Count());
            var latestSeason = seasons.MaxBy(s => s.SeasonNumber);

            foreach (var episode in orderedEpisodes)
            {
                try
                {
                    var episodeToUpdate = episode.ForeignId.IsNotNullOrWhiteSpace()
                        ? existingEpisodes.FirstOrDefault(e => e.ForeignId == episode.ForeignId)
                        : null;

                    episodeToUpdate ??= existingEpisodes.FirstOrDefault(e => e.SeasonNumber == episode.SeasonNumber && e.EpisodeNumber == episode.EpisodeNumber);

                    if (episodeToUpdate != null)
                    {
                        existingEpisodes.Remove(episodeToUpdate);
                        updateList.Add(episodeToUpdate);

                        // Anime series with newly added absolute episode number
                        if (series.SeriesType == SeriesTypes.Anime &&
                            !episodeToUpdate.AbsoluteEpisodeNumber.HasValue &&
                            episode.AbsoluteEpisodeNumber.HasValue)
                        {
                            episodeToUpdate.AbsoluteEpisodeNumberAdded = true;
                        }
                    }
                    else
                    {
                        episodeToUpdate = new Episode();
                        episodeToUpdate.Monitored = GetMonitoredStatus(episode, seasons, series);
                        newList.Add(episodeToUpdate);
                    }

                    var preserveMissingImdbMetadata = series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb &&
                                                     episodeToUpdate.Id > 0;

                    episodeToUpdate.SeriesId = series.Id;
                    episodeToUpdate.TvdbId = preserveMissingImdbMetadata && episode.TvdbId == 0
                        ? episodeToUpdate.TvdbId
                        : episode.TvdbId;

                    // A provisional IMDb supplement can report a known
                    // episode without an IMDb ID. Never erase an already
                    // saved canonical IMDb episode ID when the new payload
                    // supplies no independently identified replacement.
                    var preserveKnownImdbId =
                        preserveMissingImdbMetadata &&
                        IsCanonicalImdbEpisodeId(episodeToUpdate.ForeignId) &&
                        !IsCanonicalImdbEpisodeId(episode.ForeignId);
                    episodeToUpdate.ForeignId = preserveKnownImdbId
                        ? episodeToUpdate.ForeignId
                        : episode.ForeignId;

                    // Converted Sonarr/TVDB imports retain their original
                    // SxxExx associations and linked filenames even when
                    // IMDb uses alternate ordering. The verified IMDb ID is
                    // the crosswalk for metadata, not a mandate to renumber.
                    var preserveImportedNumbering =
                        preserveMissingImdbMetadata && episodeToUpdate.TvdbId > 0 &&
                        episode.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true;
                    if (!preserveImportedNumbering)
                    {
                        episodeToUpdate.EpisodeNumber = episode.EpisodeNumber;
                        episodeToUpdate.SeasonNumber = episode.SeasonNumber;
                    }

                    episodeToUpdate.AbsoluteEpisodeNumber = episode.AbsoluteEpisodeNumber;
                    episodeToUpdate.AiredAfterSeasonNumber = episode.AiredAfterSeasonNumber;
                    episodeToUpdate.AiredBeforeSeasonNumber = episode.AiredBeforeSeasonNumber;
                    episodeToUpdate.AiredBeforeEpisodeNumber = episode.AiredBeforeEpisodeNumber;
                    episodeToUpdate.Title = !string.IsNullOrWhiteSpace(episode.Title)
                        ? episode.Title
                        : preserveMissingImdbMetadata && !string.IsNullOrWhiteSpace(episodeToUpdate.Title)
                            ? episodeToUpdate.Title
                            : "TBA";
                    episodeToUpdate.Overview = preserveMissingImdbMetadata
                        ? episode.Overview ?? episodeToUpdate.Overview
                        : episode.Overview;
                    episodeToUpdate.AirDate = preserveMissingImdbMetadata
                        ? episode.AirDate ?? episodeToUpdate.AirDate
                        : episode.AirDate;
                    episodeToUpdate.AirDateUtc = preserveMissingImdbMetadata
                        ? episode.AirDateUtc ?? episodeToUpdate.AirDateUtc
                        : episode.AirDateUtc;
                    episodeToUpdate.Runtime = preserveMissingImdbMetadata && episode.Runtime <= 0
                        ? episodeToUpdate.Runtime
                        : episode.Runtime;
                    episodeToUpdate.FinaleType = preserveMissingImdbMetadata
                        ? episode.FinaleType ?? episodeToUpdate.FinaleType
                        : episode.FinaleType;
                    episodeToUpdate.Ratings = preserveMissingImdbMetadata
                        ? episode.Ratings ?? episodeToUpdate.Ratings
                        : episode.Ratings;
                    episodeToUpdate.Images = preserveMissingImdbMetadata &&
                                              (episode.Images == null || episode.Images.Count == 0)
                        ? episodeToUpdate.Images
                        : episode.Images;

                    // TheTVDB has a severe lack of season/series finales, this helps smooth out that limitation so they can be displayed in the UI
                    if (series.Status == SeriesStatusType.Ended &&
                        episodeToUpdate.FinaleType == null &&
                        episodeToUpdate.SeasonNumber > 0 &&
                        episodeToUpdate.SeasonNumber == latestSeason.SeasonNumber &&
                        episodeToUpdate.EpisodeNumber > 1 &&
                        episodeToUpdate.EpisodeNumber == episodesPerSeason[episodeToUpdate.SeasonNumber] &&
                        episodeToUpdate.AirDateUtc.HasValue &&
                        episodeToUpdate.AirDateUtc.Value.After(DateTime.UtcNow.AddDays(-14)) &&
                        orderedEpisodes.None(e => e.SeasonNumber == latestSeason.SeasonNumber && e.FinaleType != null))
                    {
                        episodeToUpdate.FinaleType = "series";
                    }

                    successCount++;
                }
                catch (Exception e)
                {
                    _logger.Fatal(e, "An error has occurred while updating episode info for series {0}. {1}", series, episode);
                    failCount++;
                }
            }

            UnmonitorReaddedEpisodes(series, newList, hasExisting);

            var allEpisodes = new List<Episode>();
            allEpisodes.AddRange(newList);
            allEpisodes.AddRange(updateList);

            AdjustMultiEpisodeAirTime(series, allEpisodes);
            AdjustDirectToDvdAirDate(series, allEpisodes);

            // IMDb can lag behind a verified TVDb schedule even when a
            // Series has no persisted TVDb parent ID. Missing IMDb entries
            // never authorize deleting the provisional monitored episodes.
            var preserveUnreported = series.MetadataSource == MetadataSource.SeriesMetadataSource.Imdb;
            var deletedEpisodes = preserveUnreported ? new List<Episode>() : existingEpisodes;

            if (preserveUnreported && existingEpisodes.Count > 0)
            {
                _logger.Info(
                    "Preserved {0} unreported IMDb Series episodes, monitoring values and linked files without deleting any local rows.",
                    existingEpisodes.Count);
            }

            if (deletedEpisodes.Count > 0)
            {
                _episodeService.DeleteMany(deletedEpisodes);
            }

            _episodeService.UpdateMany(updateList);
            _episodeService.InsertMany(newList);

            _eventAggregator.PublishEvent(new EpisodeInfoRefreshedEvent(series, newList, updateList, deletedEpisodes));

            if (failCount != 0)
            {
                _logger.Info("Finished episode refresh for series: {0}. Successful: {1} - Failed: {2} ",
                    series.Title,
                    successCount,
                    failCount);
            }
            else
            {
                _logger.Info("Finished episode refresh for series: {0}.", series);
            }
        }

        private bool GetMonitoredStatus(Episode episode, IEnumerable<Season> seasons, Series series)
        {
            if (episode.EpisodeNumber == 0 && episode.SeasonNumber != 1)
            {
                return false;
            }

            var season = seasons.SingleOrDefault(c => c.SeasonNumber == episode.SeasonNumber);
            return season == null || season.Monitored;
        }

        private void UnmonitorReaddedEpisodes(Series series, List<Episode> episodes, bool hasExisting)
        {
            if (series.AddOptions != null)
            {
                return;
            }

            var threshold = DateTime.UtcNow.AddDays(-14);

            var oldEpisodes = episodes.Where(e => e.AirDateUtc.HasValue && e.AirDateUtc.Value.Before(threshold)).ToList();

            if (oldEpisodes.Any())
            {
                if (hasExisting)
                {
                    _logger.Warn("Show {0} ({1}) had {2} old episodes appear, please check monitored status.", series.TvdbId, series.Title, oldEpisodes.Count);
                }
                else
                {
                    threshold = DateTime.UtcNow.AddDays(-1);

                    foreach (var episode in episodes)
                    {
                        if (episode.AirDateUtc.HasValue && episode.AirDateUtc.Value.Before(threshold))
                        {
                            episode.Monitored = false;
                        }
                    }

                    _logger.Warn("Show {0} ({1}) had {2} old episodes appear, unmonitored aired episodes to prevent unexpected downloads.", series.TvdbId, series.Title, oldEpisodes.Count);
                }
            }
        }

        private void AdjustMultiEpisodeAirTime(Series series, IEnumerable<Episode> allEpisodes)
        {
            var groups = allEpisodes.Where(c => c.AirDateUtc.HasValue)
                                    .GroupBy(e => new { e.SeasonNumber, e.AirDate })
                                    .Where(g => g.Count() > 1)
                                    .ToList();

            foreach (var group in groups)
            {
                if (group.Key.SeasonNumber != 0 && group.Count() > 3)
                {
                    _logger.Debug("Not adjusting multi-episode air times for series {0} season {1} since more than 3 episodes 'aired' on the same day", series.Title, group.Key.SeasonNumber);
                    continue;
                }

                var episodeCount = 0;

                foreach (var episode in group.OrderBy(e => e.SeasonNumber).ThenBy(e => e.EpisodeNumber))
                {
                    episode.AirDateUtc = episode.AirDateUtc.Value.AddMinutes(series.Runtime * episodeCount);
                    episodeCount++;
                }
            }
        }

        private void AdjustDirectToDvdAirDate(Series series, IList<Episode> allEpisodes)
        {
            // IMDb does not publish episode air dates. A Series premiere date
            // cannot be reused as the individual dates of every IMDb episode.
            if (series.MetadataSource != MetadataSource.SeriesMetadataSource.Imdb &&
                series.Status == SeriesStatusType.Ended &&
                allEpisodes.All(v => !v.AirDateUtc.HasValue) &&
                series.FirstAired.HasValue)
            {
                foreach (var episode in allEpisodes)
                {
                    episode.AirDateUtc = series.FirstAired;
                    episode.AirDate = series.FirstAired.Value.ToString("yyyy-MM-dd");
                }
            }
        }

        private List<Episode> MapAbsoluteEpisodeNumbers(List<Episode> remoteEpisodes)
        {
            // Return all episodes with no abs number, but distinct for those with abs number
            return remoteEpisodes.Where(e => e.AbsoluteEpisodeNumber.HasValue)
                                 .OrderByDescending(e => e.SeasonNumber)
                                 .DistinctBy(e => e.AbsoluteEpisodeNumber.Value)
                                 .Concat(remoteEpisodes.Where(e => !e.AbsoluteEpisodeNumber.HasValue))
                                 .ToList();
        }

        private IEnumerable<Episode> OrderEpisodes(Series series, List<Episode> episodes)
        {
            if (series.SeriesType == SeriesTypes.Anime)
            {
                var withAbs = episodes.Where(e => e.AbsoluteEpisodeNumber.HasValue)
                                      .OrderBy(e => e.AbsoluteEpisodeNumber);

                var withoutAbs = episodes.Where(e => !e.AbsoluteEpisodeNumber.HasValue)
                                         .OrderBy(e => e.SeasonNumber)
                                         .ThenBy(e => e.EpisodeNumber);

                return withAbs.Concat(withoutAbs);
            }

            return episodes.OrderBy(e => e.SeasonNumber).ThenBy(e => e.EpisodeNumber);
        }
    }
}
