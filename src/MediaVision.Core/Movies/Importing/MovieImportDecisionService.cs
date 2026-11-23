using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Download;
using MediaVision.Core.Download.History;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Movies.Importing;

public interface IMovieImportDecisionService
{
    MovieImportDecision Evaluate(
        Movie movie,
        MovieFile existingFile,
        RemoteMovie remoteMovie,
        DownloadClientItem downloadItem,
        string sourceFile,
        QualityModel quality,
        IReadOnlyCollection<MovieCustomFormat> customFormats);
}

public class MovieImportDecisionService : IMovieImportDecisionService
{
    private readonly IDownloadHistoryRepository _historyRepository;
    private readonly IVideoFileInfoReader _videoFileInfoReader;
    private readonly IMovieQualityProfileService _qualityProfileService;
    private readonly IMovieQualityDefinitionService _qualityDefinitionService;
    private readonly IDiskProvider _diskProvider;
    private readonly IMovieCustomFormatService _customFormatService;
    private readonly IMovieUpgradableSpecification _upgradableSpecification;
    private readonly Logger _logger;

    public MovieImportDecisionService(
        IDownloadHistoryRepository historyRepository,
        IVideoFileInfoReader videoFileInfoReader,
        IMovieQualityProfileService qualityProfileService,
        IMovieQualityDefinitionService qualityDefinitionService,
        IDiskProvider diskProvider,
        IMovieCustomFormatService customFormatService,
        IMovieUpgradableSpecification upgradableSpecification,
        Logger logger)
    {
        _historyRepository = historyRepository;
        _videoFileInfoReader = videoFileInfoReader;
        _qualityProfileService = qualityProfileService;
        _qualityDefinitionService = qualityDefinitionService;
        _diskProvider = diskProvider;
        _customFormatService = customFormatService;
        _upgradableSpecification = upgradableSpecification;
        _logger = logger;
    }

    public MovieImportDecision Evaluate(
        Movie movie,
        MovieFile existingFile,
        RemoteMovie remoteMovie,
        DownloadClientItem downloadItem,
        string sourceFile,
        QualityModel quality,
        IReadOnlyCollection<MovieCustomFormat> customFormats)
    {
        var decision = CheckDownloadComplete(downloadItem);
        if (!decision.Accepted)
        {
            return decision;
        }

        decision = CheckGrabMatchesMovie(movie, remoteMovie);
        if (!decision.Accepted)
        {
            return decision;
        }

        decision = CheckAlreadyImported(movie, existingFile, downloadItem);
        if (!decision.Accepted)
        {
            return decision;
        }

        decision = CheckAutomaticImportSize(movie, sourceFile, downloadItem, quality);
        if (!decision.Accepted)
        {
            return decision;
        }

        decision = CheckMedia(movie, remoteMovie, downloadItem, sourceFile, quality);
        if (!decision.Accepted)
        {
            return decision;
        }

        return CheckUpgrade(
            movie,
            existingFile,
            sourceFile,
            quality,
            customFormats,
            remoteMovie?.OptimizationMinimumSavingsPercent);
    }

    private static MovieImportDecision CheckDownloadComplete(
        DownloadClientItem downloadItem)
    {
        if (downloadItem == null)
        {
            return MovieImportDecision.Accept();
        }

        if (downloadItem.Status != DownloadItemStatus.Completed ||
            downloadItem.RemainingSize > 0 ||
            (downloadItem.RemainingTime.HasValue &&
             downloadItem.RemainingTime.Value > TimeSpan.Zero))
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.StillDownloading,
                "Download client still reports the Movie item as incomplete");
        }

        return MovieImportDecision.Accept();
    }

    private static MovieImportDecision CheckGrabMatchesMovie(
        Movie movie,
        RemoteMovie remoteMovie)
    {
        if (remoteMovie?.Movie != null &&
            remoteMovie.Movie.Id > 0 &&
            remoteMovie.Movie.Id != movie.Id)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.GrabMismatch,
                "Downloaded release maps to a different local Movie");
        }

        var releaseImdbId = remoteMovie?.Release?.ImdbId;
        if (releaseImdbId.IsNotNullOrWhiteSpace() &&
            movie.ImdbId.IsNotNullOrWhiteSpace() &&
            !releaseImdbId.Equals(
                movie.ImdbId,
                StringComparison.OrdinalIgnoreCase))
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.GrabMismatch,
                $"Grabbed release IMDb {releaseImdbId} does not match Movie IMDb {movie.ImdbId}");
        }

        return MovieImportDecision.Accept();
    }

    private MovieImportDecision CheckAlreadyImported(
        Movie movie,
        MovieFile existingFile,
        DownloadClientItem downloadItem)
    {
        if (existingFile == null ||
            downloadItem?.DownloadId.IsNullOrWhiteSpace() != false)
        {
            return MovieImportDecision.Accept();
        }

        var history = _historyRepository
            .FindByMovieId(movie.Id)
            .Where(item => item.DownloadId == downloadItem.DownloadId)
            .OrderByDescending(item => item.Date);

        foreach (var item in history)
        {
            if (item.EventType == DownloadHistoryEventType.DownloadGrabbed)
            {
                return MovieImportDecision.Accept();
            }

            if (item.EventType == DownloadHistoryEventType.DownloadImported)
            {
                return MovieImportDecision.Reject(
                    MovieImportRejectionReason.AlreadyImported,
                    $"Movie download was already imported at {item.Date.ToLocalTime()}");
            }
        }

        return MovieImportDecision.Accept();
    }

    private MovieImportDecision CheckAutomaticImportSize(
        Movie movie,
        string sourceFile,
        DownloadClientItem downloadItem,
        QualityModel quality)
    {
        // A manual file import can explicitly override the automation policy.
        // Completed-download handling must never bypass Movies quality sizes,
        // even if the original grab used a legacy profile with missing limits.
        if (downloadItem == null)
        {
            return MovieImportDecision.Accept();
        }

        if (quality?.Quality == null || movie.Runtime <= 0)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.InvalidSize,
                "Cannot validate automatic Movie import size without known quality and runtime");
        }

        var profile = _qualityProfileService.GetForMovie(movie);
        var profileItems = profile.Items ?? new List<MediaVision.Core.Profiles.Qualities.QualityProfileQualityItem>();
        var item = profileItems
            .FirstOrDefault(x => x.Quality?.Id == quality.Quality.Id);
        item ??= profileItems
            .Where(x => x.Quality == null)
            .SelectMany(x => x.Items)
            .FirstOrDefault(x => x.Quality?.Id == quality.Quality.Id);
        var definition = _qualityDefinitionService.Get(quality.Quality);

        var minimum = item?.MinSize ?? definition.MinSize;
        var maximum = item?.MaxSize ?? definition.MaxSize;
        var size = _diskProvider.GetFileSize(sourceFile);

        if (size <= 0)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.InvalidSize,
                "Cannot determine Movie file size before automatic import");
        }

        if (minimum is > 0 && size < minimum.Value.Megabytes() * movie.Runtime)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.BelowMinimumSize,
                $"Movie file size is below minimum allowed {minimum.Value.Megabytes() * movie.Runtime} bytes for {movie.Runtime} minutes");
        }

        if (maximum is > 0 && size > maximum.Value.Megabytes() * movie.Runtime)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.AboveMaximumSize,
                $"Movie file size {size} bytes exceeds maximum allowed {maximum.Value.Megabytes() * movie.Runtime} bytes for {movie.Runtime} minutes");
        }

        return MovieImportDecision.Accept();
    }

    private MovieImportDecision CheckMedia(
        Movie movie,
        RemoteMovie remoteMovie,
        DownloadClientItem downloadItem,
        string sourceFile,
        QualityModel quality)
    {
        var optimize = downloadItem != null &&
            remoteMovie?.OptimizationMinimumSavingsPercent.HasValue == true;

        // Automatic RSS and Optimize imports must never promote an EXTRAS
        // directory, a trailer, sample, or unpacked archive-part as the film.
        // Manual imports with no tracked download stay operator-controlled.
        if (downloadItem != null &&
            (MovieOptimizationSafetyPolicy.IsCompanionOrArchive(Path.GetFileName(sourceFile)) ||
             MovieOptimizationSafetyPolicy.IsCompanionOrArchive(Path.GetFileName(Path.GetDirectoryName(sourceFile))) ||
             MovieOptimizationSafetyPolicy.IsCompanionOrArchive(remoteMovie?.Release?.Title)))
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.InvalidMedia,
                "Automatic Movie import cannot replace the feature with extras or archive parts");
        }

        if (optimize)
        {
            var issue = MovieOptimizationSafetyPolicy.GetReleaseIssue(
                movie, remoteMovie.Release?.Title, remoteMovie.ParsedMovieInfo);
            if (issue != null)
            {
                return MovieImportDecision.Reject(MovieImportRejectionReason.GrabMismatch, issue);
            }
        }

        var mediaInfo = _videoFileInfoReader.GetMediaInfo(sourceFile);
        if (mediaInfo == null)
        {
            if (optimize)
            {
                return MovieImportDecision.Reject(
                    MovieImportRejectionReason.InvalidMedia,
                    "Completed Optimize file must have readable video metadata before replacement");
            }

            _logger.Debug("Unable to read Movie media info from {0}; skipping audio-track validation", sourceFile);
            return MovieImportDecision.Accept();
        }

        if (mediaInfo.AudioStreams == null || mediaInfo.AudioStreams.Count == 0)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.NoAudio,
                "No audio tracks detected in Movie file");
        }

        if (optimize)
        {
            var issue = MovieOptimizationSafetyPolicy.GetActualFileIssue(
                movie, quality, mediaInfo, remoteMovie.Release?.Title, sourceFile);
            if (issue != null)
            {
                return MovieImportDecision.Reject(MovieImportRejectionReason.InvalidMedia, issue);
            }
        }

        return MovieImportDecision.Accept();
    }

    private MovieImportDecision CheckUpgrade(
        Movie movie,
        MovieFile existingFile,
        string sourceFile,
        QualityModel quality,
        IReadOnlyCollection<MovieCustomFormat> customFormats,
        int? optimizationMinimumSavingsPercent)
    {
        // An Optimize-tagged download is a replacement, not an ordinary
        // quality upgrade or fresh movie import. If the previous file
        // disappeared, there is no proven baseline for its savings contract.
        var optimize = optimizationMinimumSavingsPercent.HasValue;
        if (existingFile == null ||
            existingFile.Quality == null ||
            quality?.Quality == null)
        {
            return optimize
                ? MovieImportDecision.Reject(
                    MovieImportRejectionReason.NotUpgrade,
                    "Optimize requires a registered existing Movie file and known quality to compare")
                : MovieImportDecision.Accept();
        }

        var profile = _qualityProfileService.GetForMovie(movie);
        var currentFormats = _customFormatService
            .GetByIds(existingFile.CustomFormatIds ?? new List<int>())
            .Cast<CustomFormat>()
            .ToList();
        var newFormats = (customFormats ?? Array.Empty<MovieCustomFormat>())
            .Cast<CustomFormat>()
            .ToList();

        var reason = _upgradableSpecification.IsUpgradable(
            profile,
            existingFile.Quality,
            currentFormats,
            quality,
            newFormats);

        if (!optimize &&
            reason == MediaVision.Core.DecisionEngine.UpgradeableRejectReason.None)
        {
            return MovieImportDecision.Accept();
        }

        // Always enforce the original Optimize savings contract, even when
        // the ordinary upgrade decider prefers a new revision or format.
        // Recheck the actual COMPLETED file size independently, not the
        // indexer's estimated release size. A smaller same-quality file
        // only replaces an oversized/preference-exceeding file when it is
        // profile-compliant, preserves quality/revisions/formats, and
        // meaningfully improves the configured preferred-size fit.
        // The explicit Optimize grab applied the user's threshold before
        // downloading; import must not use a larger threshold after restart.
        if (optimizationMinimumSavingsPercent is not int minimumSavingsPercent ||
            !SizeOptimizationPolicy.IsValidPercentage(minimumSavingsPercent) ||
            profile?.Items == null ||
            quality.Quality == null ||
            movie?.Runtime is not > 0 ||
            string.IsNullOrWhiteSpace(sourceFile))
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.NotUpgrade,
                $"Downloaded Movie file is not an allowed upgrade: {reason}");
        }

        var profileItem = profile.Items
            .Where(group => group != null)
            .SelectMany(group => group.Quality == null
                ? group.Items ?? new List<MediaVision.Core.Profiles.Qualities.QualityProfileQualityItem>()
                : new List<MediaVision.Core.Profiles.Qualities.QualityProfileQualityItem> { group })
            .FirstOrDefault(item => item.Quality?.Id == quality.Quality.Id);

        if (profileItem?.Allowed == true && movie.Runtime > 0)
        {
            var definition = _qualityDefinitionService.Get(quality.Quality);
            var realSize = _diskProvider.GetFileSize(sourceFile);

            if (definition != null &&
                SizeOptimizationPolicy.CanReplace(
                    profile,
                    existingFile.Quality,
                    quality,
                    existingFile.Size,
                    realSize,
                    movie.Runtime,
                    profileItem.MinSize ?? definition.MinSize,
                    profileItem.PreferredSize ?? definition.PreferredSize,
                    profileItem.MaxSize ?? definition.MaxSize,
                    profile.CalculateCustomFormatScore(currentFormats),
                    profile.CalculateCustomFormatScore(newFormats),
                    minimumSavingsPercent))
            {
                return MovieImportDecision.Accept();
            }
        }

        return MovieImportDecision.Reject(
            MovieImportRejectionReason.NotUpgrade,
            optimize
                ? $"Completed Optimize Movie file did not satisfy the saved {optimizationMinimumSavingsPercent}% saving, same-quality, preferred-size and custom-format safety checks"
                : $"Downloaded Movie file is not an allowed upgrade: {reason}");
    }
}
