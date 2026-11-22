using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Datastore;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Download.History;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Indexers;
using MediaVision.Core.Languages;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Blocklisting;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Core.Movies.Profiles.Releases;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Profiles.Releases;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieReleaseDecisionService
    {
        void Evaluate(RemoteMovie remoteMovie);
    }

    public class MovieReleaseDecisionService : IMovieReleaseDecisionService
    {
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IMovieQualityDefinitionService _qualityDefinitionService;
        private readonly IMovieTrackedDownloadService _trackedDownloadService;
        private readonly IDownloadHistoryRepository _downloadHistoryRepository;
        private readonly IMovieCustomFormatService _customFormatService;
        private readonly IMovieCustomFormatCalculationService _customFormatCalculationService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieUpgradableSpecification _upgradableSpecification;
        private readonly IMovieBlocklistService _movieBlocklistService;
        private readonly IMovieIndexerConfigService _indexerConfigService;
        private readonly IMovieIndexerFactory _movieIndexerFactory;
        private readonly IMovieDelayProfileService _delayProfileService;
        private readonly IMoviePendingReleaseService _pendingReleaseService;
        private readonly IMovieQualityConfigService _qualityConfigService;
        private readonly IMovieReleaseProfileService _releaseProfileService;
        private readonly ITermMatcherService _termMatcherService;

        public MovieReleaseDecisionService(
            IMovieQualityProfileService qualityProfileService,
            IMovieQualityDefinitionService qualityDefinitionService,
            IMovieTrackedDownloadService trackedDownloadService,
            IDownloadHistoryRepository downloadHistoryRepository,
            IMovieCustomFormatService customFormatService,
            IMovieCustomFormatCalculationService customFormatCalculationService,
            IMovieFileService movieFileService,
            IMovieUpgradableSpecification upgradableSpecification,
            IMovieBlocklistService movieBlocklistService,
            IMovieIndexerConfigService indexerConfigService,
            IMovieIndexerFactory movieIndexerFactory,
            IMovieDelayProfileService delayProfileService,
            IMoviePendingReleaseService pendingReleaseService,
            IMovieQualityConfigService qualityConfigService,
            IMovieReleaseProfileService releaseProfileService,
            ITermMatcherService termMatcherService)
        {
            _qualityProfileService = qualityProfileService;
            _qualityDefinitionService = qualityDefinitionService;
            _trackedDownloadService = trackedDownloadService;
            _downloadHistoryRepository = downloadHistoryRepository;
            _customFormatService = customFormatService;
            _customFormatCalculationService = customFormatCalculationService;
            _movieFileService = movieFileService;
            _upgradableSpecification = upgradableSpecification;
            _movieBlocklistService = movieBlocklistService;
            _indexerConfigService = indexerConfigService;
            _movieIndexerFactory = movieIndexerFactory;
            _delayProfileService = delayProfileService;
            _pendingReleaseService = pendingReleaseService;
            _qualityConfigService = qualityConfigService;
            _releaseProfileService = releaseProfileService;
            _termMatcherService = termMatcherService;
        }

        public void Evaluate(RemoteMovie remoteMovie)
        {
            remoteMovie.Rejections.Clear();

            var movie = remoteMovie.Movie;

            // Shared RSS/search guard: companion extras and archive parts are
            // never eligible as standalone feature films.
            if (MovieOptimizationSafetyPolicy.IsCompanionOrArchive(remoteMovie.Release?.Title))
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.UnableToParse,
                    "Companion extras and archive-part releases are not Movie features");
                return;
            }

            if (remoteMovie.OptimizationMinimumSavingsPercent.HasValue)
            {
                var issue = MovieOptimizationSafetyPolicy.GetReleaseIssue(
                    movie, remoteMovie.Release?.Title, remoteMovie.ParsedMovieInfo);
                if (issue != null)
                {
                    Reject(remoteMovie, DownloadRejectionReason.UnableToParse, issue);
                    return;
                }
            }

            if (_movieBlocklistService.Blocklisted(movie.Id, remoteMovie.Release))
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.Blocklisted,
                    "Movie release is blocklisted");
                return;
            }

            if (!MeetsProtocolPolicy(remoteMovie))
            {
                return;
            }

            if (!MeetsIndexerPolicy(remoteMovie))
            {
                return;
            }

            if (!MeetsAvailabilityPolicy(remoteMovie))
            {
                return;
            }

            if (!MeetsHardcodedSubsPolicy(remoteMovie))
            {
                return;
            }

            if (!MeetsReleaseProfilePolicy(remoteMovie))
            {
                return;
            }

            var profile = _qualityProfileService.GetForMovie(movie);
            if (!MeetsLanguagePolicy(remoteMovie, profile))
            {
                return;
            }

            var movieFormats = _customFormatCalculationService.ParseCustomFormat(
                remoteMovie,
                remoteMovie.Release?.Size ?? 0);

            remoteMovie.CustomFormats = movieFormats.Cast<CustomFormat>().ToList();
            remoteMovie.CustomFormatScore = profile.CalculateCustomFormatScore(remoteMovie.CustomFormats);

            var quality = remoteMovie.ParsedMovieInfo?.Quality;

            if (quality?.Quality == null)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.UnableToParse,
                    "Unable to determine Movie release quality");
                return;
            }

            var profileItem = FindQualityItem(profile, quality.Quality);
            if (profileItem == null || !profileItem.Allowed)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.QualityNotWanted,
                    $"{quality.Quality} is not wanted in Movie profile '{profile.Name}'");
                return;
            }

            if (!MeetsSizePolicy(remoteMovie, profileItem, quality.Quality))
            {
                return;
            }

            if (remoteMovie.CustomFormatScore < profile.MinFormatScore)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.CustomFormatMinimumScore,
                    $"Movie custom format score {remoteMovie.CustomFormatScore} is below minimum {profile.MinFormatScore}");
                return;
            }

            if (!MeetsActiveMovieQueuePolicy(remoteMovie, profile, quality))
            {
                return;
            }

            if (!MeetsRecentMovieGrabHistoryPolicy(remoteMovie))
            {
                return;
            }

            var currentFile = GetBestCurrentFile(movie.Id, profile);

            if (!MeetsDelayPolicy(
                    remoteMovie,
                    profile,
                    currentFile))
            {
                return;
            }

            if (remoteMovie.OptimizationMinimumSavingsPercent.HasValue &&
                currentFile?.Quality == null)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.DiskNotUpgrade,
                    "Optimize requires a registered existing Movie file");
                return;
            }

            if (currentFile?.Quality != null)
            {
                var currentFormats = _customFormatService
                    .GetByIds(currentFile.CustomFormatIds ?? new List<int>())
                    .Cast<CustomFormat>()
                    .ToList();

                // Ordinary RSS upgrades and size-only Optimize have separate
                // purposes, but share all earlier release eligibility rules.
                // Even a normal-quality upgrade MUST satisfy the explicit
                // same-quality size-saving policy during Optimize; otherwise
                // a larger release could be grabbed for a space-saving run.
                if (remoteMovie.OptimizationMinimumSavingsPercent.HasValue)
                {
                    if (!IsSizeOptimizationAllowed(remoteMovie, profile, profileItem, currentFile, currentFormats))
                    {
                        Reject(
                            remoteMovie,
                            DownloadRejectionReason.DiskNotUpgrade,
                            "Movie release does not satisfy the approved Optimize size-saving policy");
                        return;
                    }
                }
                else
                {
                    var reason = _upgradableSpecification.IsUpgradable(
                        profile,
                        currentFile.Quality,
                        currentFormats,
                        quality,
                        remoteMovie.CustomFormats);

                    if (reason != UpgradeableRejectReason.None)
                    {
                        Reject(remoteMovie, MapReason(reason), BuildUpgradeMessage(reason));
                        return;
                    }
                }
            }

            remoteMovie.DownloadAllowed = true;
        }

        private bool MeetsActiveMovieQueuePolicy(RemoteMovie candidate, MovieQualityProfile profile, QualityModel quality)
        {
            var queue = _trackedDownloadService.GetTrackedDownloads();
            if (queue == null)
            {
                return true;
            }

            foreach (var tracked in queue)
            {
                if (tracked == null ||
                    !tracked.IsTrackable ||
                    tracked.State == TrackedDownloadState.FailedPending ||
                    tracked.State == TrackedDownloadState.Failed ||
                    tracked.State == TrackedDownloadState.Imported ||
                    tracked.State == TrackedDownloadState.Ignored)
                {
                    continue;
                }

                var existing = tracked.RemoteMovie;
                if (existing?.Movie?.Id != candidate.Movie.Id ||
                    existing.ParsedMovieInfo?.Quality?.Quality == null)
                {
                    continue;
                }

                var queuedFormats = _customFormatCalculationService
                    .ParseCustomFormat(existing, existing.Release?.Size ?? 0)?
                    .Cast<CustomFormat>().ToList() ?? new List<CustomFormat>();
                var reason = _upgradableSpecification.IsUpgradable(
                    profile,
                    existing.ParsedMovieInfo.Quality,
                    queuedFormats,
                    quality,
                    candidate.CustomFormats);

                if (reason == UpgradeableRejectReason.None)
                {
                    continue;
                }

                Reject(
                    candidate,
                    MapQueueReason(reason),
                    $"Queued Movie release is already of equal or higher preference: {reason}");
                return false;
            }

            return true;
        }

        private static DownloadRejectionReason MapQueueReason(UpgradeableRejectReason reason)
        {
            return reason switch
            {
                UpgradeableRejectReason.BetterQuality => DownloadRejectionReason.QueueHigherPreference,
                UpgradeableRejectReason.BetterRevision => DownloadRejectionReason.QueueHigherRevision,
                UpgradeableRejectReason.QualityCutoff => DownloadRejectionReason.QueueCutoffMet,
                UpgradeableRejectReason.CustomFormatScore => DownloadRejectionReason.QueueCustomFormatScore,
                UpgradeableRejectReason.CustomFormatCutoff => DownloadRejectionReason.QueueCustomFormatCutoffMet,
                UpgradeableRejectReason.MinCustomFormatScore => DownloadRejectionReason.QueueCustomFormatScoreIncrement,
                UpgradeableRejectReason.UpgradesNotAllowed => DownloadRejectionReason.QueueUpgradesNotAllowed,
                _ => DownloadRejectionReason.Unknown
            };
        }

        private bool MeetsRecentMovieGrabHistoryPolicy(RemoteMovie candidate)
        {
            // Radarr scopes its recent-grab history rule to RSS. A user
            // search is allowed to retry a release deliberately.
            if (candidate.ReleaseSource != ReleaseSourceType.Rss ||
                candidate.UserInvokedSearch)
            {
                return true;
            }

            var last = _downloadHistoryRepository.FindByMovieId(candidate.Movie.Id)?
                .OrderByDescending(item => item.Date)
                .FirstOrDefault();

            if (last?.EventType != DownloadHistoryEventType.DownloadGrabbed ||
                last.Date < DateTime.UtcNow.AddHours(-12))
            {
                return true;
            }

            var grabbedTitle = last.SourceTitle ?? last.Release?.Title;
            var candidateTitle = candidate.Release?.Title;
            if (string.IsNullOrWhiteSpace(grabbedTitle) ||
                string.IsNullOrWhiteSpace(candidateTitle) ||
                !string.Equals(grabbedTitle, candidateTitle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            Reject(candidate,
                DownloadRejectionReason.MovieRecentlyGrabbed,
                "The same Movie release was grabbed recently and is awaiting queue confirmation");
            return false;
        }

        private static bool MeetsLanguagePolicy(RemoteMovie remoteMovie, MovieQualityProfile profile)
        {
            // -1 = Any (the default for every pre-existing Movie profile).
            if (profile.LanguageId == -1)
            {
                return true;
            }

            Language wanted;
            if (profile.LanguageId == -2)
            {
                var original = remoteMovie.Movie.OriginalLanguage?.Trim();
                wanted = string.IsNullOrEmpty(original)
                    ? null
                    : IsoLanguages.Find(original.ToLowerInvariant())?.Language ??
                      Language.All.FirstOrDefault(language =>
                          language.Name.Equals(original, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                wanted = Language.All.FirstOrDefault(language =>
                    language.Id > 0 && language.Id == profile.LanguageId);
            }

            var found = remoteMovie.Languages?.Any(language => language == wanted) == true ||
                remoteMovie.ParsedMovieInfo?.Languages?.Any(language => language == wanted) == true;

            if (wanted != null && found)
            {
                return true;
            }

            Reject(remoteMovie,
                DownloadRejectionReason.MovieLanguageNotWanted,
                wanted == null
                    ? "The original Movie language is unavailable or unsupported"
                    : $"Movie profile requires {wanted.Name} audio, but the release language does not match");

            return false;
        }

        private bool MeetsProtocolPolicy(RemoteMovie remoteMovie)
        {
            var delayProfile = GetDelayProfile(remoteMovie.Movie);

            if (remoteMovie.Release.DownloadProtocol ==
                    DownloadProtocol.Usenet &&
                !delayProfile.EnableUsenet)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.ProtocolDisabled,
                    "Usenet is not enabled for this Movie");
                return false;
            }

            if (remoteMovie.Release.DownloadProtocol ==
                    DownloadProtocol.Torrent &&
                !delayProfile.EnableTorrent)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.ProtocolDisabled,
                    "Torrent is not enabled for this Movie");
                return false;
            }

            return true;
        }

        private bool MeetsDelayPolicy(
            RemoteMovie remoteMovie,
            QualityProfile qualityProfile,
            MovieFile currentFile)
        {
            if (remoteMovie.UserInvokedSearch)
            {
                return true;
            }

            var delayProfile = GetDelayProfile(remoteMovie.Movie);
            var protocol = remoteMovie.Release.DownloadProtocol;
            var delay = delayProfile.GetProtocolDelay(protocol);

            if (delay <= 0)
            {
                return true;
            }

            var isPreferredProtocol =
                protocol == delayProfile.PreferredProtocol;
            var qualityComparer =
                new QualityModelComparer(qualityProfile);

            if (isPreferredProtocol &&
                currentFile?.Quality != null &&
                GetMovieQualityConfig().DownloadPropersAndRepacks ==
                    ProperDownloadTypes.PreferAndUpgrade)
            {
                var newQuality =
                    remoteMovie.ParsedMovieInfo?.Quality;
                var currentQuality = currentFile.Quality;
                var qualityCompare = qualityComparer.Compare(
                    newQuality?.Quality,
                    currentQuality.Quality);

                if (qualityCompare == 0 &&
                    newQuality?.Revision.CompareTo(
                        currentQuality.Revision) > 0)
                {
                    return true;
                }
            }

            if (delayProfile.BypassIfHighestQuality &&
                isPreferredProtocol)
            {
                var bestQuality =
                    qualityProfile.LastAllowedQuality();
                var releaseQuality =
                    remoteMovie.ParsedMovieInfo?.Quality?.Quality;

                if (releaseQuality != null &&
                    qualityComparer.Compare(
                        releaseQuality,
                        bestQuality) >= 0)
                {
                    return true;
                }
            }

            if (delayProfile.BypassIfAboveCustomFormatScore &&
                isPreferredProtocol &&
                remoteMovie.CustomFormatScore >=
                    delayProfile.MinimumCustomFormatScore)
            {
                return true;
            }

            var oldest = _pendingReleaseService
                .OldestPendingRelease(remoteMovie.Movie.Id);

            if (oldest?.Release != null &&
                oldest.Release.AgeMinutes > delay)
            {
                return true;
            }

            if (remoteMovie.Release.AgeMinutes < delay)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.MinimumAgeDelay,
                    "Waiting for better Movie release",
                    RejectionType.Temporary);
                return false;
            }

            return true;
        }

        private MovieDelayProfile GetDelayProfile(Movie movie)
        {
            return _delayProfileService.BestForTags(
                       movie.Tags ?? new HashSet<int>()) ??
                   MovieDelayProfile.Default;
        }

        private MovieQualityConfig GetMovieQualityConfig()
        {
            return _qualityConfigService.GetConfig() ??
                   MovieQualityConfig.Default;
        }

        private bool MeetsIndexerPolicy(RemoteMovie remoteMovie)
        {
            var release = remoteMovie.Release;

            // RSS discovery already filters Movie indexer tags. Apply the
            // same Movie-owned policy to manual and direct decisions too.
            if (release.IndexerId > 0 && remoteMovie.Movie?.Tags != null)
            {
                MovieIndexerDefinition indexer;
                try
                {
                    indexer = _movieIndexerFactory.Get(release.IndexerId);
                }
                catch (ModelNotFoundException)
                {
                    indexer = null;
                }

                if (indexer?.Tags?.Count > 0 &&
                    !indexer.Tags.Intersect(remoteMovie.Movie.Tags).Any())
                {
                    Reject(remoteMovie,
                        DownloadRejectionReason.NoMatchingTag,
                        "Movie tags do not match any of the indexer tags");
                    return false;
                }
            }

            // Required torrent flags belong to the persisted Movie indexer.
            // Never use the Series indexer settings or transport instance.
            if (release.DownloadProtocol == DownloadProtocol.Torrent &&
                release.IndexerId > 0)
            {
                MovieIndexerDefinition movieIndexer;
                try
                {
                    movieIndexer = _movieIndexerFactory.Get(release.IndexerId);
                }
                catch (ModelNotFoundException)
                {
                    movieIndexer = null;
                }

                if (movieIndexer?.Settings is IMovieRequiredIndexerFlagsSettings flagSettings)
                {
                    var required = flagSettings.RequiredFlags?.ToList();
                    if (required?.Count > 0 &&
                        !required.Any(flag =>
                            flag > 0 &&
                            (release.IndexerFlags & (IndexerFlags)flag) == (IndexerFlags)flag))
                    {
                        Reject(remoteMovie,
                            DownloadRejectionReason.MovieRequiredIndexerFlags,
                            "Torrent does not have any of the Movie indexer's required flags");
                        return false;
                    }
                }

                if (release is TorrentInfo torrent &&
                    movieIndexer?.Settings is ITorrentIndexerSettings torrentSettings &&
                    torrent.Seeders.HasValue &&
                    torrent.Seeders.Value < torrentSettings.MinimumSeeders)
                {
                    Reject(remoteMovie,
                        DownloadRejectionReason.MinimumSeeders,
                        $"Not enough seeders: {torrent.Seeders.Value}. Minimum seeders: {torrentSettings.MinimumSeeders}");
                    return false;
                }
            }

            var config = _indexerConfigService.GetConfig();

            if (release.DownloadProtocol == DownloadProtocol.Usenet)
            {
                var minimumAge = config.MinimumAge;
                if (minimumAge > 0 && release.AgeMinutes < minimumAge)
                {
                    var ageRounded = Math.Round(release.AgeMinutes, 1);
                    Reject(
                        remoteMovie,
                        DownloadRejectionReason.MinimumAge,
                        $"Only {ageRounded} minutes old, minimum age is {minimumAge} minutes",
                        RejectionType.Temporary);
                    return false;
                }

                var retention = config.Retention;
                if (retention > 0 && release.Age > retention)
                {
                    Reject(
                        remoteMovie,
                        DownloadRejectionReason.MaximumAge,
                        "Older than configured Movie retention");
                    return false;
                }
            }

            var maximumSize = config.MaximumSize.Megabytes();
            if (maximumSize > 0 && release.Size > 0 && release.Size > maximumSize)
            {
                Reject(
                    remoteMovie,
                    DownloadRejectionReason.MaximumSizeExceeded,
                    $"{release.Size.SizeSuffix()} is too big, maximum Movie size is {maximumSize.SizeSuffix()}");
                return false;
            }

            return true;
        }

        private bool MeetsAvailabilityPolicy(RemoteMovie remoteMovie)
        {
            if (remoteMovie.UserInvokedSearch)
            {
                return true;
            }

            var config = _indexerConfigService.GetConfig();
            if (remoteMovie.Movie.IsAvailable(config.AvailabilityDelay))
            {
                return true;
            }

            Reject(
                remoteMovie,
                DownloadRejectionReason.Availability,
                $"Movie will only be considered available {config.AvailabilityDelay} days after {remoteMovie.Movie.MinimumAvailability}");

            return false;
        }

        private bool MeetsHardcodedSubsPolicy(RemoteMovie remoteMovie)
        {
            var hardcodedSubs = remoteMovie.ParsedMovieInfo?.HardcodedSubs;
            if (hardcodedSubs.IsNullOrWhiteSpace())
            {
                return true;
            }

            var config = _indexerConfigService.GetConfig();
            if (config.AllowHardcodedSubs)
            {
                return true;
            }

            var allowed = (config.WhitelistedHardcodedSubs ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(value => value.Trim())
                .Where(value => value.IsNotNullOrWhiteSpace())
                .Any(value => hardcodedSubs.Contains(value, StringComparison.OrdinalIgnoreCase));

            if (allowed)
            {
                return true;
            }

            Reject(
                remoteMovie,
                DownloadRejectionReason.HardcodeSubtitles,
                $"Hardcoded subtitles found: {hardcodedSubs}");

            return false;
        }

        private bool MeetsReleaseProfilePolicy(RemoteMovie remoteMovie)
        {
            var title = remoteMovie.Release.Title;
            var profiles = _releaseProfileService.EnabledForTags(
                remoteMovie.Movie.Tags ?? new HashSet<int>(),
                remoteMovie.Release.IndexerId);

            foreach (var profile in profiles.Where(profile => profile.Required.Any()))
            {
                var found = profile.Required
                    .Where(term => _termMatcherService.IsMatch(term, title))
                    .ToList();

                if (found.Empty())
                {
                    Reject(
                        remoteMovie,
                        DownloadRejectionReason.MustContainMissing,
                        $"Does not contain one of the required terms: {string.Join(", ", profile.Required)}");
                    return false;
                }
            }

            foreach (var profile in profiles.Where(profile => profile.Ignored.Any()))
            {
                var found = profile.Ignored
                    .Where(term => _termMatcherService.IsMatch(term, title))
                    .ToList();

                if (found.Any())
                {
                    Reject(
                        remoteMovie,
                        DownloadRejectionReason.MustNotContainPresent,
                        $"Contains these ignored terms: {string.Join(", ", found)}");
                    return false;
                }
            }

            return true;
        }

        private bool IsSizeOptimizationAllowed(
            RemoteMovie candidate,
            QualityProfile profile,
            QualityProfileQualityItem item,
            MovieFile existingFile,
            List<CustomFormat> currentFormats)
        {
            if (candidate.OptimizationMinimumSavingsPercent is not int minimumSavings ||
                candidate.Movie?.Runtime is not > 0 ||
                candidate.Release == null ||
                existingFile?.Quality == null ||
                item?.Allowed != true)
            {
                return false;
            }

            var definition = _qualityDefinitionService.Get(
                candidate.ParsedMovieInfo.Quality.Quality);
            if (definition == null)
            {
                return false;
            }

            return SizeOptimizationPolicy.CanReplace(
                profile,
                existingFile.Quality,
                candidate.ParsedMovieInfo.Quality,
                existingFile.Size,
                candidate.Release.Size,
                candidate.Movie.Runtime,
                item.MinSize ?? definition.MinSize,
                item.PreferredSize ?? definition.PreferredSize,
                item.MaxSize ?? definition.MaxSize,
                profile.CalculateCustomFormatScore(currentFormats),
                candidate.CustomFormatScore,
                minimumSavings);
        }

        private MovieFile GetBestCurrentFile(int movieId, QualityProfile profile)
        {
            MovieFile best = null;
            var comparer = new QualityModelComparer(profile);

            foreach (var movieFile in _movieFileService.GetFilesByMovie(movieId)
                                                      .Where(file => file.Quality != null))
            {
                if (best == null)
                {
                    best = movieFile;
                    continue;
                }

                var qualityCompare = comparer.Compare(movieFile.Quality, best.Quality);
                if (qualityCompare > 0)
                {
                    best = movieFile;
                    continue;
                }

                if (qualityCompare == 0 &&
                    GetFormatScore(profile, movieFile) > GetFormatScore(profile, best))
                {
                    best = movieFile;
                }
            }

            return best;
        }

        private int GetFormatScore(QualityProfile profile, MovieFile movieFile)
        {
            var formats = _customFormatService
                .GetByIds(movieFile.CustomFormatIds ?? new List<int>())
                .Cast<CustomFormat>()
                .ToList();

            return profile.CalculateCustomFormatScore(formats);
        }

        private static QualityProfileQualityItem FindQualityItem(
            QualityProfile profile,
            Quality quality)
        {
            foreach (var item in profile.Items)
            {
                if (item.Quality?.Id == quality.Id)
                {
                    return item;
                }

                var grouped = item.Items.FirstOrDefault(
                    groupItem => groupItem.Quality?.Id == quality.Id);

                if (grouped != null)
                {
                    return new QualityProfileQualityItem
                    {
                        Quality = grouped.Quality,
                        Allowed = item.Allowed,
                        MinSize = grouped.MinSize,
                        MaxSize = grouped.MaxSize,
                        PreferredSize = grouped.PreferredSize
                    };
                }
            }

            return null;
        }

        private bool MeetsSizePolicy(
            RemoteMovie remoteMovie,
            QualityProfileQualityItem profileItem,
            Quality quality)
        {
            // Imported legacy Movie profiles may contain Allowed/Cutoff but no
            // per-item size fields. Use Movies' own Quality Definitions as the
            // source of truth for missing bounds (never Series definitions).
            var minimum = profileItem.MinSize;
            var maximum = profileItem.MaxSize;

            if (!minimum.HasValue || !maximum.HasValue)
            {
                var definition = _qualityDefinitionService.Get(quality);
                minimum ??= definition.MinSize;
                maximum ??= definition.MaxSize;
            }

            var releaseSize = remoteMovie.Release?.Size ?? 0;
            if (releaseSize <= 0)
            {
                if (maximum is > 0)
                {
                    Reject(remoteMovie,
                        DownloadRejectionReason.Unknown,
                        "Movie release size is unknown; cannot enforce Movie maximum size");
                    return false;
                }

                return true;
            }

            var runtime = remoteMovie.Movie.Runtime;
            if (runtime <= 0)
            {
                Reject(remoteMovie,
                    DownloadRejectionReason.UnknownRuntime,
                    "Movie runtime is 0, unable to validate release size");
                return false;
            }

            if (minimum.HasValue)
            {
                var minimumSize = minimum.Value.Megabytes() * runtime;

                if (releaseSize < minimumSize)
                {
                    Reject(remoteMovie,
                        DownloadRejectionReason.BelowMinimumSize,
                        $"{releaseSize.SizeSuffix()} is smaller than minimum allowed {minimumSize.SizeSuffix()} (for {runtime}min)");
                    return false;
                }
            }

            if (maximum is > 0)
            {
                var maximumSize = maximum.Value.Megabytes() * runtime;

                if (releaseSize > maximumSize)
                {
                    Reject(remoteMovie,
                        DownloadRejectionReason.AboveMaximumSize,
                        $"{releaseSize.SizeSuffix()} is larger than maximum allowed {maximumSize.SizeSuffix()} (for {runtime}min)");
                    return false;
                }
            }

            return true;
        }

        private static void Reject(
            RemoteMovie remoteMovie,
            DownloadRejectionReason reason,
            string message,
            RejectionType type = RejectionType.Permanent)
        {
            remoteMovie.DownloadAllowed = false;
            remoteMovie.Rejections.Add(new DownloadRejection(reason, message, type));
        }

        private static DownloadRejectionReason MapReason(UpgradeableRejectReason reason)
        {
            return reason switch
            {
                UpgradeableRejectReason.BetterQuality => DownloadRejectionReason.DiskHigherPreference,
                UpgradeableRejectReason.BetterRevision => DownloadRejectionReason.DiskHigherRevision,
                UpgradeableRejectReason.QualityCutoff => DownloadRejectionReason.DiskCutoffMet,
                UpgradeableRejectReason.CustomFormatScore => DownloadRejectionReason.DiskCustomFormatScore,
                UpgradeableRejectReason.CustomFormatCutoff => DownloadRejectionReason.DiskCustomFormatCutoffMet,
                UpgradeableRejectReason.MinCustomFormatScore => DownloadRejectionReason.DiskCustomFormatScoreIncrement,
                UpgradeableRejectReason.UpgradesNotAllowed => DownloadRejectionReason.DiskUpgradesNotAllowed,
                _ => DownloadRejectionReason.Unknown
            };
        }

        private static string BuildUpgradeMessage(UpgradeableRejectReason reason)
        {
            return reason switch
            {
                UpgradeableRejectReason.BetterQuality => "Existing Movie file has a better quality",
                UpgradeableRejectReason.BetterRevision => "Existing Movie file has a better revision",
                UpgradeableRejectReason.QualityCutoff => "Existing Movie file meets the quality cutoff",
                UpgradeableRejectReason.CustomFormatScore => "Movie release does not improve the existing custom format score",
                UpgradeableRejectReason.CustomFormatCutoff => "Existing Movie file meets the custom format cutoff",
                UpgradeableRejectReason.MinCustomFormatScore => "Movie release does not meet the minimum custom format score increment",
                UpgradeableRejectReason.UpgradesNotAllowed => "Movie quality profile does not allow upgrades",
                _ => "Movie release is not an allowed upgrade"
            };
        }
    }
}
