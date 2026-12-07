using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Indexers;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.ExtraFiles;
using MediaVision.Core.Movies.Importing;
using MediaVision.Core.Movies.Importing.Manual;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Parser;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Download
{
    public interface IMovieCompletedDownloadService
    {
        void Check(MovieTrackedDownload trackedDownload);
        void Import(MovieTrackedDownload trackedDownload);
        void ImportManual(
            MovieTrackedDownload trackedDownload,
            string sourceFile,
            MovieImportMode importMode);
    }

    public class MovieCompletedDownloadService : IMovieCompletedDownloadService
    {
        private readonly IMovieProvideDownloadClient _downloadClientProvider;
        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IDiskScanService _diskScanService;
        private readonly IMovieFileService _movieFileService;
        private readonly IDeleteMovieFiles _movieFileDeletionService;
        private readonly IMovieParsingService _movieParsingService;
        private readonly IVideoFileInfoReader _videoFileInfoReader;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IMovieService _movieService;
        private readonly IMovieCustomFormatCalculationService _customFormatCalculationService;
        private readonly IMovieImportDecisionService _movieImportDecisionService;
        private readonly IMovieDownloadConfigService _downloadConfigService;
        private readonly IMovieMediaManagementConfigService _mediaManagementConfigService;
        private readonly IMovieMediaFileAttributeService _mediaFileAttributeService;
        private readonly IMovieExtraFileService _movieExtraFileService;
        private readonly IMovieImportScriptService _movieImportScriptService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public MovieCompletedDownloadService(
            IMovieProvideDownloadClient downloadClientProvider,
            IDiskProvider diskProvider,
            IDiskTransferService diskTransferService,
            IDiskScanService diskScanService,
            IMovieFileService movieFileService,
            IDeleteMovieFiles movieFileDeletionService,
            IMovieParsingService movieParsingService,
            IVideoFileInfoReader videoFileInfoReader,
            IMoviePathBuilder moviePathBuilder,
            IMovieService movieService,
            IMovieCustomFormatCalculationService customFormatCalculationService,
            IMovieImportDecisionService movieImportDecisionService,
            IMovieDownloadConfigService downloadConfigService,
            IMovieMediaManagementConfigService mediaManagementConfigService,
            IMovieMediaFileAttributeService mediaFileAttributeService,
            IMovieExtraFileService movieExtraFileService,
            IMovieImportScriptService movieImportScriptService,
            IEventAggregator eventAggregator,
            Logger logger)
        {
            _downloadClientProvider = downloadClientProvider;
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _diskScanService = diskScanService;
            _movieFileService = movieFileService;
            _movieFileDeletionService = movieFileDeletionService;
            _movieParsingService = movieParsingService;
            _videoFileInfoReader = videoFileInfoReader;
            _moviePathBuilder = moviePathBuilder;
            _movieService = movieService;
            _customFormatCalculationService = customFormatCalculationService;
            _movieImportDecisionService = movieImportDecisionService;
            _downloadConfigService = downloadConfigService;
            _mediaManagementConfigService = mediaManagementConfigService;
            _mediaFileAttributeService = mediaFileAttributeService;
            _movieExtraFileService = movieExtraFileService;
            _movieImportScriptService = movieImportScriptService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public void Check(MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload.DownloadItem.Status != DownloadItemStatus.Completed)
            {
                return;
            }

            if (trackedDownload.State != TrackedDownloadState.Downloading &&
                trackedDownload.State != TrackedDownloadState.ImportBlocked)
            {
                return;
            }

            if (trackedDownload.RemoteMovie?.Movie == null)
            {
                trackedDownload.Warn("Unable to resolve local Movie for completed download");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            if (!TrySetImportItem(trackedDownload))
            {
                return;
            }

            trackedDownload.State = TrackedDownloadState.ImportPending;
        }

        public void Import(MovieTrackedDownload trackedDownload)
        {
            if (trackedDownload.RemoteMovie?.Movie == null)
            {
                trackedDownload.Warn("Unable to resolve local Movie for import");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            if (!TrySetImportItem(trackedDownload))
            {
                return;
            }

            var movie = trackedDownload.RemoteMovie.Movie;
            if (movie.Path.IsNullOrWhiteSpace())
            {
                if (movie.RootFolderId <= 0)
                {
                    trackedDownload.Warn("Movie does not have an import path or assigned Movie root folder");
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }

                movie.Path = _moviePathBuilder.BuildPath(movie);
                _movieService.UpdateMovie(movie);
            }

            var outputPath = trackedDownload.ImportItem.OutputPath.FullPath;
            var files = GetVideoFiles(outputPath);

            if (files.Length == 0)
            {
                trackedDownload.Warn("No video files found for Movie import in {0}", outputPath);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            if (!TrySelectMovieFile(movie, files, trackedDownload, out var sourceFile, out var parsed))
            {
                return;
            }

            ImportSelectedFile(
                trackedDownload,
                movie,
                sourceFile,
                parsed,
                null,
                true,
                false);
        }

        public void ImportManual(
            MovieTrackedDownload trackedDownload,
            string sourceFile,
            MovieImportMode importMode)
        {
            if (trackedDownload.RemoteMovie?.Movie == null)
            {
                trackedDownload.Warn("Unable to resolve local Movie for manual import");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var movie = trackedDownload.RemoteMovie.Movie;
            if (movie.Path.IsNullOrWhiteSpace())
            {
                if (movie.RootFolderId <= 0)
                {
                    trackedDownload.Warn("Movie does not have an import path or assigned Movie root folder");
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }

                movie.Path = _moviePathBuilder.BuildPath(movie);
                _movieService.UpdateMovie(movie);
            }

            if (!_diskProvider.FileExists(sourceFile))
            {
                trackedDownload.Warn("Movie manual import file does not exist: {0}", sourceFile);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            if (!MediaFileExtensions.Extensions.Contains(Path.GetExtension(sourceFile)))
            {
                trackedDownload.Warn("Movie manual import path is not a supported video file: {0}", sourceFile);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var parsed = _movieParsingService.ParseAndMap(
                Path.GetFileNameWithoutExtension(sourceFile),
                movie.ImdbId);

            ImportSelectedFile(
                trackedDownload,
                movie,
                sourceFile,
                parsed,
                importMode,
                false,
                movie.Path.IsParentPath(sourceFile));
        }

        private void ImportSelectedFile(
            MovieTrackedDownload trackedDownload,
            Movie movie,
            string sourceFile,
            Parser.Model.RemoteMovie parsed,
            MovieImportMode? importMode,
            bool enforceImportDecision,
            bool sourceIsInMovieFolder)
        {
            var existingFiles = _movieFileService.GetFilesByMovie(movie.Id) ?? [];

            if (existingFiles.Count > 1)
            {
                trackedDownload.Warn(
                    "Movie '{0}' has multiple tracked files; automatic upgrade import is blocked until the library state is reconciled",
                    movie.Title);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var existingFile = existingFiles.SingleOrDefault();

            // Capture the exact previous size before any deletion/transfer.
            var previousFileSize = existingFile?.Size;
            var existingFilePath = existingFile == null
                ? null
                : GetMovieFilePath(movie, existingFile);
            var sourceIsTrackedFile =
                existingFilePath.IsNotNullOrWhiteSpace() &&
                sourceFile.PathEquals(existingFilePath);
            var isUpgrade = existingFile != null && !sourceIsTrackedFile;

            // All AUTOMATED Movie upgrades must stage and register a separate
            // playable candidate before removing any existing file. Manual
            // in-library replacement remains a distinct operator path.
            var protectedAutomaticReplacement = isUpgrade && enforceImportDecision;

            // Already-in-library downloads must never replace an existing
            // Movie file in place without a separate, verified destination.
            if (protectedAutomaticReplacement && sourceIsInMovieFolder)
            {
                trackedDownload.Warn(
                    "Automatic Movie upgrade from inside the library needs manual review; original retained");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            _diskProvider.EnsureFolder(movie.Path);
            _mediaFileAttributeService.SetFolderPermissions(movie.Path);

            var sourceSize = _diskProvider.GetFileSize(sourceFile);
            var mediaManagementConfig = _mediaManagementConfigService.GetConfig() ?? MovieMediaManagementConfig.Default;

            if (!sourceIsInMovieFolder &&
                !mediaManagementConfig.SkipFreeSpaceCheckWhenImporting)
            {
                var freeSpace = _diskProvider.GetAvailableSpace(movie.Path);

                if (freeSpace.HasValue &&
                    freeSpace.Value <
                    sourceSize + mediaManagementConfig.MinimumFreeSpaceWhenImporting.Megabytes())
                {
                    trackedDownload.Warn(
                        "Not enough free space ({0}) to import Movie file {1} ({2})",
                        freeSpace.Value,
                        sourceFile,
                        sourceSize);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }
            }

            var quality = trackedDownload.RemoteMovie?.ParsedMovieInfo?.Quality ?? parsed?.ParsedMovieInfo?.Quality;
            var edition = trackedDownload.RemoteMovie?.ParsedMovieInfo?.Edition ??
                          parsed?.ParsedMovieInfo?.Edition;
            var releaseGroup = trackedDownload.RemoteMovie?.ParsedMovieInfo?.ReleaseGroup ??
                               parsed?.ParsedMovieInfo?.ReleaseGroup;
            var formatRemoteMovie = trackedDownload.RemoteMovie;

            if (formatRemoteMovie?.ParsedMovieInfo == null && parsed?.ParsedMovieInfo != null)
            {
                formatRemoteMovie = new Parser.Model.RemoteMovie
                {
                    Movie = movie,
                    ParsedMovieInfo = parsed.ParsedMovieInfo,
                    Release = trackedDownload.RemoteMovie?.Release,
                    Languages = trackedDownload.RemoteMovie?.Languages ?? []
                };
            }

            var customFormats = formatRemoteMovie?.ParsedMovieInfo == null
                ? []
                : _customFormatCalculationService.ParseCustomFormat(
                    formatRemoteMovie,
                    sourceSize);

            if (enforceImportDecision)
            {
                var importDecision = _movieImportDecisionService.Evaluate(
                    movie,
                    existingFile,
                    trackedDownload.RemoteMovie,
                    trackedDownload.DownloadItem,
                    sourceFile,
                    quality,
                    customFormats);

                if (!importDecision.Accepted)
                {
                    trackedDownload.Warn(
                        "Movie import rejected ({0}): {1}",
                        importDecision.Reason,
                        importDecision.Message);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }
            }

            if (sourceIsInMovieFolder)
            {
                ImportExistingLibraryFile(
                    trackedDownload,
                    movie,
                    existingFile,
                    sourceIsTrackedFile,
                    sourceFile,
                    sourceSize,
                    quality,
                    edition,
                    releaseGroup,
                    customFormats,
                    isUpgrade);
                return;
            }

            var movieFile = new MovieFile
            {
                MovieId = movie.Id,
                Path = sourceFile,
                DateAdded = DateTime.UtcNow,
                OriginalFilePath = sourceFile,
                SourceTitle = trackedDownload.DownloadItem.Title,
                DownloadId = trackedDownload.DownloadItem.DownloadId,
                Quality = quality,
                Edition = edition,
                ReleaseGroup = releaseGroup,
                Languages = formatRemoteMovie?.Languages ?? parsed?.ParsedMovieInfo?.Languages ?? [],
                IndexerFlags = formatRemoteMovie?.Release?.IndexerFlags ?? 0,
                CustomFormatIds = customFormats.Select(format => format.Id).ToList()
            };

            if (mediaManagementConfig.EnableMediaInfo)
            {
                try
                {
                    movieFile.MediaInfo =
                        _videoFileInfoReader.GetMediaInfo(sourceFile);
                }
                catch (Exception ex)
                {
                    _logger.Debug(
                        ex,
                        "Unable to read Movie MediaInfo before naming: {0}",
                        sourceFile);
                }
            }

            var destinationFile = _moviePathBuilder.BuildFilePath(movie, movieFile);
            movieFile.Path = destinationFile;
            movieFile.RelativePath = movie.Path.GetRelativePath(destinationFile);

            var destinationFolder = Path.GetDirectoryName(destinationFile);
            _diskProvider.EnsureFolder(destinationFolder);
            _mediaFileAttributeService.SetFolderPermissions(destinationFolder);

            var destinationIsExistingFile =
                existingFilePath.IsNotNullOrWhiteSpace() &&
                destinationFile.PathEquals(existingFilePath, StringComparison.Ordinal);

            if (_diskProvider.FileExists(destinationFile) &&
                !destinationIsExistingFile)
            {
                trackedDownload.Warn("Destination Movie file already exists: {0}", destinationFile);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var transferDestination = destinationIsExistingFile
                ? GetUpgradeStagingPath(destinationFile)
                : destinationFile;

            if (transferDestination.PathNotEquals(destinationFile) &&
                _diskProvider.FileExists(transferDestination))
            {
                trackedDownload.Warn(
                    "Movie upgrade staging destination already exists: {0}",
                    transferDestination);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var transferMode = GetTransferMode(trackedDownload.Protocol, importMode);
            trackedDownload.State = TrackedDownloadState.Importing;

            ScriptImportInfo scriptImportInfo;

            try
            {
                scriptImportInfo = _movieImportScriptService.TryImport(
                    sourceFile,
                    transferDestination,
                    movie,
                    movieFile,
                    trackedDownload.DownloadItem,
                    customFormats,
                    trackedDownload.RemoteMovie?.CustomFormatScore ?? 0,
                    transferMode);
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Movie script import failed for {0}",
                    trackedDownload.DownloadItem.Title);
                trackedDownload.Warn(
                    "Movie script import failed: {0}",
                    ex.Message);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            var finalFile = transferDestination;

            if (scriptImportInfo.Decision == ScriptImportDecision.DeferMove)
            {
                _logger.Info(
                    "Importing Movie file '{0}' to '{1}' using {2}",
                    sourceFile,
                    transferDestination,
                    transferMode);
                _diskTransferService.TransferFile(
                    sourceFile,
                    transferDestination,
                    transferMode);
            }
            else if (scriptImportInfo.Decision == ScriptImportDecision.MoveComplete)
            {
                finalFile = scriptImportInfo.MediaFile ?? transferDestination;

                if (!_diskProvider.FileExists(finalFile))
                {
                    trackedDownload.Warn(
                        "Movie import script reported completion but media file does not exist: {0}",
                        finalFile);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }

                if (!movie.Path.IsParentPath(finalFile))
                {
                    trackedDownload.Warn(
                        "Movie import script returned media file outside Movie folder: {0}",
                        finalFile);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }
            }
            else if (scriptImportInfo.Decision == ScriptImportDecision.RenameRequested)
            {
                var scriptFile = scriptImportInfo.MediaFile ?? transferDestination;

                if (!_diskProvider.FileExists(scriptFile))
                {
                    trackedDownload.Warn(
                        "Movie import script requested rename but media file does not exist: {0}",
                        scriptFile);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }

                if (scriptFile.PathNotEquals(transferDestination))
                {
                    if (_diskProvider.FileExists(transferDestination))
                    {
                        trackedDownload.Warn(
                            "Movie import script rename destination already exists: {0}",
                            transferDestination);
                        trackedDownload.State = TrackedDownloadState.ImportBlocked;
                        return;
                    }

                    _diskTransferService.TransferFile(
                        scriptFile,
                        transferDestination,
                        TransferMode.Move);
                }

                finalFile = transferDestination;
            }
            else
            {
                trackedDownload.Warn(
                    "Movie import script returned unsupported move decision: {0}",
                    scriptImportInfo.Decision);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            if (isUpgrade)
            {
                if (destinationIsExistingFile &&
                    finalFile.PathEquals(destinationFile, StringComparison.Ordinal))
                {
                    trackedDownload.Warn(
                        "Movie import script returned the existing Movie file path during an upgrade; automatic replacement stopped to protect the tracked file");
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }

                if (!protectedAutomaticReplacement)
                {
                    try
                    {
                        _movieFileDeletionService.DeleteMovieFile(
                            movie,
                            existingFile,
                            DeleteMediaFileReason.Upgrade);
                    }
                    catch (Exception ex)
                    {
                        _logger.Warn(
                            ex,
                            "Unable to remove existing Movie file during upgrade for {0}",
                            movie.Title);
                        trackedDownload.Warn(
                            "Unable to remove existing Movie file during upgrade: {0}",
                            ex.Message);
                        trackedDownload.State = TrackedDownloadState.ImportBlocked;
                        return;
                    }

                    if (finalFile.PathNotEquals(destinationFile))
                    {
                        if (_diskProvider.FileExists(destinationFile))
                        {
                            trackedDownload.Warn(
                                "Movie upgrade destination still exists after removing the previous file: {0}",
                                destinationFile);
                            trackedDownload.State = TrackedDownloadState.ImportBlocked;
                            return;
                        }

                        _diskTransferService.TransferFile(
                            finalFile,
                            destinationFile,
                            TransferMode.Move);
                        finalFile = destinationFile;
                    }
                }
            }

            _mediaFileAttributeService.SetFilePermissions(finalFile);

            movieFile.Path = finalFile;
            movieFile.RelativePath = movie.Path.GetRelativePath(finalFile);
            movieFile.Size = _diskProvider.GetFileSize(finalFile);
            if (protectedAutomaticReplacement &&
                (!_diskProvider.FileExists(finalFile) ||
                 movieFile.Size <= 0 ||
                 movieFile.Size != sourceSize ||
                 finalFile.PathEquals(existingFilePath)))
            {
                trackedDownload.Warn(
                    "Automatic Movie upgrade did not produce a separate valid file; original retained");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return;
            }

            movieFile = _movieFileService.Add(movieFile);

            _movieExtraFileService.RegisterExisting(
                movie,
                movieFile,
                scriptImportInfo.PossibleExtraFiles);

            if (scriptImportInfo.ImportExtraFiles)
            {
                _movieExtraFileService.Import(
                    movie,
                    movieFile,
                    sourceFile,
                    transferMode);
            }

            if (protectedAutomaticReplacement)
            {
                // Candidate and extras are fully transferred and registered.
                // The original stays physically and in the DB until now,
                // for ordinary upgrades as well as size-only Optimize.
                try
                {
                    _movieFileDeletionService.DeleteMovieFile(
                        movie,
                        existingFile,
                        DeleteMediaFileReason.Upgrade);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Movie replacement imported but prior-file cleanup failed for {0}", movie.Title);
                    trackedDownload.Warn(
                        "Replacement imported but old Movie cleanup requires manual review: {0}",
                        ex.Message);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }
            }

            if (protectedAutomaticReplacement && finalFile.PathNotEquals(destinationFile) &&
                ProtectedReplacementName.FinalPath(finalFile) == destinationFile)
            {
                var previousRelativePath = movieFile.RelativePath;
                var finalized = ProtectedReplacementName.TryFinalize(
                    finalFile,
                    movieFile.Size,
                    _diskProvider,
                    path =>
                    {
                        movieFile.Path = path;
                        movieFile.RelativePath = movie.Path.GetRelativePath(path);
                        _movieFileService.Update(movieFile);
                    },
                    () => Path.Combine(movie.Path, _movieFileService.Get(movieFile.Id).RelativePath),
                    _logger);

                if (finalized)
                {
                    _eventAggregator.PublishEvent(new MovieRenamedEvent(movie, new List<RenamedMovieFile>
                    {
                        new RenamedMovieFile { MovieFile = movieFile, PreviousPath = finalFile, PreviousRelativePath = previousRelativePath }
                    }));
                }
                else
                {
                    movieFile.Path = finalFile;
                    movieFile.RelativePath = previousRelativePath;
                }
            }

            trackedDownload.State = TrackedDownloadState.Imported;
            trackedDownload.IsTrackable = false;

            _eventAggregator.PublishEvent(
                new MovieDownloadCompletedEvent(
                    trackedDownload,
                    movie.Id,
                    movieFile,
                    isUpgrade,
                    isUpgrade ? previousFileSize : null,
                    protectedAutomaticReplacement ? existingFilePath : null));
        }

        private void ImportExistingLibraryFile(
            MovieTrackedDownload trackedDownload,
            Movie movie,
            MovieFile existingFile,
            bool sourceIsTrackedFile,
            string sourceFile,
            long sourceSize,
            QualityModel quality,
            string edition,
            string releaseGroup,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            bool isUpgrade)
        {
            var originalSize = existingFile?.Size;
            if (isUpgrade)
            {
                try
                {
                    _movieFileDeletionService.DeleteMovieFile(
                        movie,
                        existingFile,
                        DeleteMediaFileReason.Upgrade);
                }
                catch (Exception ex)
                {
                    _logger.Warn(
                        ex,
                        "Unable to remove existing Movie file during manual in-place replacement for {0}",
                        movie.Title);
                    trackedDownload.Warn(
                        "Unable to remove existing Movie file during manual replacement: {0}",
                        ex.Message);
                    trackedDownload.State = TrackedDownloadState.ImportBlocked;
                    return;
                }
            }

            _mediaFileAttributeService.SetFilePermissions(sourceFile);

            var sourceTitle =
                trackedDownload.DownloadItem?.Title ??
                Path.GetFileNameWithoutExtension(sourceFile);
            var downloadId =
                trackedDownload.DownloadItem?.DownloadId ??
                string.Empty;
            MovieFile movieFile;

            if (sourceIsTrackedFile)
            {
                existingFile.Path = sourceFile;
                existingFile.RelativePath = movie.Path.GetRelativePath(sourceFile);
                existingFile.Size = sourceSize;
                existingFile.OriginalFilePath =
                    existingFile.OriginalFilePath.IsNotNullOrWhiteSpace()
                        ? existingFile.OriginalFilePath
                        : sourceFile;
                existingFile.SourceTitle = sourceTitle;
                existingFile.DownloadId = downloadId.IsNotNullOrWhiteSpace()
                    ? downloadId
                    : existingFile.DownloadId;
                existingFile.Quality = quality;
                existingFile.Edition = edition;
                existingFile.ReleaseGroup = releaseGroup;
                existingFile.Languages = trackedDownload.RemoteMovie?.Languages ?? existingFile.Languages;
                existingFile.IndexerFlags =
                    trackedDownload.RemoteMovie?.Release?.IndexerFlags ?? existingFile.IndexerFlags;
                existingFile.CustomFormatIds =
                    customFormats.Select(format => format.Id).ToList();
                movieFile = _movieFileService.Update(existingFile);
            }
            else
            {
                movieFile = _movieFileService.Add(new MovieFile
                {
                    MovieId = movie.Id,
                    RelativePath = movie.Path.GetRelativePath(sourceFile),
                    Path = sourceFile,
                    Size = sourceSize,
                    DateAdded = DateTime.UtcNow,
                    OriginalFilePath = sourceFile,
                    SourceTitle = sourceTitle,
                    DownloadId = downloadId,
                    Quality = quality,
                    Edition = edition,
                    ReleaseGroup = releaseGroup,
                    Languages = trackedDownload.RemoteMovie?.Languages ?? [],
                    IndexerFlags = trackedDownload.RemoteMovie?.Release?.IndexerFlags ?? 0,
                    CustomFormatIds =
                        customFormats.Select(format => format.Id).ToList()
                });
            }

            _movieExtraFileService.RegisterExisting(
                movie,
                movieFile,
                Array.Empty<string>());

            trackedDownload.State = TrackedDownloadState.Imported;
            trackedDownload.IsTrackable = false;

            _eventAggregator.PublishEvent(
                new MovieDownloadCompletedEvent(
                    trackedDownload,
                    movie.Id,
                    movieFile,
                    isUpgrade,
                    isUpgrade ? originalSize : null));
        }

        private bool TrySetImportItem(MovieTrackedDownload trackedDownload)
        {
            var movieDownloadClient = _downloadClientProvider.Get(trackedDownload.DownloadClient);

            trackedDownload.ImportItem = movieDownloadClient.GetMovieImportItem(
                trackedDownload.DownloadItem,
                trackedDownload.ImportItem);

            if (trackedDownload.ImportItem == null || trackedDownload.ImportItem.OutputPath.IsEmpty)
            {
                trackedDownload.Warn("Movie download does not contain an import path");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return false;
            }

            var path = trackedDownload.ImportItem.OutputPath.FullPath;
            if (!_diskProvider.FolderExists(path) && !_diskProvider.FileExists(path))
            {
                trackedDownload.Warn("Movie import path does not exist: {0}", path);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return false;
            }

            return true;
        }

        private bool TrySelectMovieFile(
            Movie movie,
            IReadOnlyCollection<string> files,
            MovieTrackedDownload trackedDownload,
            out string sourceFile,
            out Parser.Model.RemoteMovie parsedMovie)
        {
            sourceFile = null;
            parsedMovie = null;

            var matching = new List<(string File, Parser.Model.RemoteMovie Parsed)>();
            var unmatched = new List<(string File, Parser.Model.RemoteMovie Parsed)>();
            var foreign = new List<(string File, Parser.Model.RemoteMovie Parsed)>();
            var sampleCount = 0;

            foreach (var file in files)
            {
                if (IsDefiniteSample(movie, file))
                {
                    sampleCount++;
                    continue;
                }

                var parsed = _movieParsingService.ParseAndMap(Path.GetFileNameWithoutExtension(file));

                if (parsed?.Movie?.Id == movie.Id)
                {
                    matching.Add((file, parsed));
                }
                else if (parsed?.Movie != null)
                {
                    foreign.Add((file, parsed));
                }
                else
                {
                    unmatched.Add((file, parsed));
                }
            }

            if (matching.Count == 1)
            {
                sourceFile = matching[0].File;
                parsedMovie = matching[0].Parsed;
                return true;
            }

            if (matching.Count > 1)
            {
                trackedDownload.Warn(
                    "Multiple non-sample video files matched Movie '{0}' during automatic import; manual import is required",
                    movie.Title);
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return false;
            }

            if (unmatched.Count == 1 && foreign.Count == 0)
            {
                sourceFile = unmatched[0].File;
                parsedMovie = unmatched[0].Parsed;
                return true;
            }

            if (unmatched.Count == 0 && foreign.Count == 1)
            {
                trackedDownload.Warn("Movie file matched a different local Movie; automatic import stopped");
                trackedDownload.State = TrackedDownloadState.ImportBlocked;
                return false;
            }

            trackedDownload.Warn(
                "Unable to select a unique Movie file for automatic import from {0} video files ({1} samples, {2} unmatched, {3} other Movies)",
                files.Count,
                sampleCount,
                unmatched.Count,
                foreign.Count);
            trackedDownload.State = TrackedDownloadState.ImportBlocked;
            return false;
        }

        private bool IsDefiniteSample(Movie movie, string path)
        {
            var extension = Path.GetExtension(path);

            if (extension.Equals(".flv", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".strm", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".iso", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".img", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".m2ts", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var runtime = _videoFileInfoReader.GetRunTime(path);
            if (!runtime.HasValue)
            {
                _logger.Debug("Unable to determine Movie sample runtime for {0}; keeping the file as an import candidate", path);
                return false;
            }

            var expectedRuntime = movie.Runtime;
            var minimumSeconds = expectedRuntime switch
            {
                <= 3 => 15,
                <= 10 => 90,
                <= 30 => 300,
                _ => 600
            };

            if (runtime.Value.TotalSeconds <= 0)
            {
                _logger.Debug("Movie import candidate {0} has zero runtime and is treated as a sample", path);
                return true;
            }

            if (runtime.Value.TotalSeconds < minimumSeconds)
            {
                _logger.Debug(
                    "Movie import candidate {0} appears to be a sample. Runtime: {1} seconds. Expected at least: {2} seconds",
                    path,
                    runtime.Value.TotalSeconds,
                    minimumSeconds);
                return true;
            }

            return false;
        }

        private static string GetMovieFilePath(Movie movie, MovieFile movieFile)
        {
            return movieFile.Path.IsNotNullOrWhiteSpace()
                ? movieFile.Path
                : Path.Combine(movie.Path, movieFile.RelativePath);
        }

        private static string GetUpgradeStagingPath(string destinationFile)
        {
            var directory = Path.GetDirectoryName(destinationFile);
            var fileName = Path.GetFileNameWithoutExtension(destinationFile);
            var extension = Path.GetExtension(destinationFile);

            return Path.Combine(
                directory,
                $"{fileName}.mediavision-upgrade-{Guid.NewGuid():N}{extension}");
        }

        private string[] GetVideoFiles(string outputPath)
        {
            if (_diskProvider.FileExists(outputPath))
            {
                return MediaFileExtensions.Extensions.Contains(Path.GetExtension(outputPath))
                    ? [outputPath]
                    : [];
            }

            return _diskScanService.GetVideoFiles(outputPath, true);
        }

        private TransferMode GetTransferMode(
            DownloadProtocol protocol,
            MovieImportMode? importMode = null)
        {
            if (importMode == MovieImportMode.Move)
            {
                return TransferMode.Move;
            }

            if (importMode == MovieImportMode.Copy)
            {
                return TransferMode.Copy;
            }

            if (protocol == DownloadProtocol.Torrent)
            {
                return _downloadConfigService.GetConfig().CopyUsingHardlinks ? TransferMode.HardLinkOrCopy : TransferMode.Copy;
            }

            return TransferMode.Move;
        }
    }
}
