using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Download;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Indexers;
using MediaVision.Core.Languages;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Movies.Importing.Manual;

public interface IMovieManualImportService
{
    List<MovieManualImportItem> GetMediaFiles(int movieId);
    List<MovieManualImportItem> GetMediaFiles(
        string path,
        string downloadId,
        int? movieId,
        bool filterExistingFiles);
    MovieManualImportItem ReprocessItem(
        string path,
        string downloadId,
        int movieId,
        string releaseGroup,
        QualityModel quality,
        List<Language> languages,
        string edition,
        int indexerFlags);
}

public class MovieManualImportService :
    IMovieManualImportService,
    IExecute<MovieManualImportCommand>
{
    private readonly IDiskProvider _diskProvider;
    private readonly IDiskScanService _diskScanService;
    private readonly IMovieParsingService _movieParsingService;
    private readonly IMovieService _movieService;
    private readonly IMovieFileService _movieFileService;
    private readonly IMovieCustomFormatCalculationService _customFormatCalculationService;
    private readonly IMovieQualityProfileService _qualityProfileService;
    private readonly IMovieImportDecisionService _importDecisionService;
    private readonly IMovieTrackedDownloadService _trackedDownloadService;
    private readonly IMovieCompletedDownloadService _completedDownloadService;
    private readonly Logger _logger;

    public MovieManualImportService(
        IDiskProvider diskProvider,
        IDiskScanService diskScanService,
        IMovieParsingService movieParsingService,
        IMovieService movieService,
        IMovieFileService movieFileService,
        IMovieCustomFormatCalculationService customFormatCalculationService,
        IMovieQualityProfileService qualityProfileService,
        IMovieImportDecisionService importDecisionService,
        IMovieTrackedDownloadService trackedDownloadService,
        IMovieCompletedDownloadService completedDownloadService,
        Logger logger)
    {
        _diskProvider = diskProvider;
        _diskScanService = diskScanService;
        _movieParsingService = movieParsingService;
        _movieService = movieService;
        _movieFileService = movieFileService;
        _customFormatCalculationService = customFormatCalculationService;
        _qualityProfileService = qualityProfileService;
        _importDecisionService = importDecisionService;
        _trackedDownloadService = trackedDownloadService;
        _completedDownloadService = completedDownloadService;
        _logger = logger;
    }

    public List<MovieManualImportItem> GetMediaFiles(int movieId)
    {
        var movie = _movieService.GetMovie(movieId);
        var items = (_movieFileService.GetFilesByMovie(movieId) ?? [])
            .Select(movieFile => MapExistingFile(movie, movieFile))
            .ToList();

        if (!_diskProvider.FolderExists(movie.Path))
        {
            return items;
        }

        var existingPaths = items
            .Select(item => item.Path)
            .Where(path => path.IsNotNullOrWhiteSpace())
            .ToList();

        var files = _diskScanService
            .FilterPaths(movie.Path, _diskScanService.GetVideoFiles(movie.Path))
            .Where(path => existingPaths.All(existing => existing.PathNotEquals(path)))
            .ToList();

        items.AddRange(files.Select(file =>
            ProcessFile(movie.Path, file, null, movie)));

        return items;
    }

    public List<MovieManualImportItem> GetMediaFiles(
        string path,
        string downloadId,
        int? movieId,
        bool filterExistingFiles)
    {
        var trackedDownload = GetTrackedDownload(downloadId);

        if (path.IsNullOrWhiteSpace() && trackedDownload != null)
        {
            path = trackedDownload.ImportItem != null &&
                   !trackedDownload.ImportItem.OutputPath.IsEmpty
                ? trackedDownload.ImportItem.OutputPath.FullPath
                : trackedDownload.DownloadItem?.OutputPath.FullPath;
        }

        if (path.IsNullOrWhiteSpace())
        {
            return [];
        }

        var movie = movieId.HasValue
            ? _movieService.GetMovie(movieId.Value)
            : trackedDownload?.RemoteMovie?.Movie;

        if (_diskProvider.FileExists(path))
        {
            return
            [
                ProcessFile(
                    Path.GetDirectoryName(path) ?? string.Empty,
                    path,
                    downloadId,
                    movie)
            ];
        }

        if (!_diskProvider.FolderExists(path))
        {
            return [];
        }

        var files = _diskScanService
            .FilterPaths(path, _diskScanService.GetVideoFiles(path))
            .ToList();

        if (filterExistingFiles)
        {
            var existingPaths = _movieFileService
                .GetAllFiles()
                .Select(GetAbsolutePath)
                .Where(existing => existing.IsNotNullOrWhiteSpace())
                .ToList();

            files = files
                .Where(file => existingPaths.All(existing => existing.PathNotEquals(file)))
                .ToList();
        }

        return files
            .Select(file => ProcessFile(path, file, downloadId, movie))
            .ToList();
    }

    public MovieManualImportItem ReprocessItem(
        string path,
        string downloadId,
        int movieId,
        string releaseGroup,
        QualityModel quality,
        List<Language> languages,
        string edition,
        int indexerFlags)
    {
        var movie = _movieService.GetMovie(movieId);
        return ProcessFile(
            Path.GetDirectoryName(path) ?? string.Empty,
            path,
            downloadId,
            movie,
            releaseGroup,
            quality,
            languages,
            edition,
            indexerFlags);
    }

    public void Execute(MovieManualImportCommand message)
    {
        if (message.Files == null || message.Files.Count == 0)
        {
            return;
        }

        _logger.ProgressTrace(
            "Manually importing {0} Movie files using mode {1}",
            message.Files.Count,
            message.ImportMode);

        foreach (var file in message.Files)
        {
            // An explicitly supplied Movie download ID must identify one client-owned item.
            // Do not silently downgrade ambiguity to an untracked manual import.
            if (!file.DownloadId.IsNullOrWhiteSpace() &&
                _trackedDownloadService.GetTrackedDownloads()?
                    .Count(tracked => string.Equals(
                        tracked.DownloadItem?.DownloadId,
                        file.DownloadId,
                        StringComparison.Ordinal)) > 1)
            {
                throw new InvalidOperationException(
                    $"Movie manual import download ID '{file.DownloadId}' is ambiguous across Movie download clients");
            }

            var item = ReprocessItem(
                file.Path,
                file.DownloadId,
                file.MovieId,
                file.ReleaseGroup,
                file.Quality,
                file.Languages,
                file.Edition,
                file.IndexerFlags);

            if (item.Movie == null)
            {
                throw new InvalidOperationException(
                    $"Unable to resolve Movie for manual import file '{file.Path}'");
            }

            var trackedDownload = BuildTrackedDownload(item, file.DownloadId);

            _completedDownloadService.ImportManual(
                trackedDownload,
                file.Path,
                message.ImportMode);

            if (trackedDownload.State != TrackedDownloadState.Imported)
            {
                var messageText = trackedDownload.StatusMessages?
                    .SelectMany(status => status.Messages)
                    .FirstOrDefault();

                throw new InvalidOperationException(
                    messageText.IsNullOrWhiteSpace()
                        ? $"Movie manual import failed for '{file.Path}'"
                        : messageText);
            }
        }
    }

    private MovieManualImportItem ProcessFile(
        string basePath,
        string file,
        string downloadId,
        Movie movie = null,
        string releaseGroup = null,
        QualityModel quality = null,
        List<Language> languages = null,
        string edition = null,
        int indexerFlags = 0)
    {
        var trackedDownload = GetTrackedDownload(downloadId);
        var parsed = MovieTitleParser.ParseTitle(Path.GetFileNameWithoutExtension(file)) ??
                     new ParsedMovieInfo
                     {
                         ReleaseTitle = Path.GetFileNameWithoutExtension(file),
                         Quality = new QualityModel(Quality.Unknown),
                         Languages = []
                     };

        var mapped = _movieParsingService.Map(parsed);
        movie ??= trackedDownload?.RemoteMovie?.Movie ?? mapped?.Movie;

        if (quality != null && quality.Quality != Quality.Unknown)
        {
            parsed.Quality = quality;
        }

        if (languages is { Count: > 0 } &&
            languages.Any(language => language != null && language != Language.Unknown))
        {
            parsed.Languages = languages;
        }

        if (releaseGroup.IsNotNullOrWhiteSpace())
        {
            parsed.ReleaseGroup = releaseGroup.Trim();
        }

        if (edition != null)
        {
            parsed.Edition = edition.IsNullOrWhiteSpace()
                ? null
                : edition.Trim();
        }

        var flags = indexerFlags != 0
            ? (IndexerFlags)indexerFlags
            : trackedDownload?.RemoteMovie?.Release?.IndexerFlags ?? 0;

        var remoteMovie = new RemoteMovie
        {
            Movie = movie,
            ParsedMovieInfo = parsed,
            OptimizationMinimumSavingsPercent =
                trackedDownload?.RemoteMovie?.OptimizationMinimumSavingsPercent,
            Languages = parsed.Languages ?? [],
            Release = new ReleaseInfo
            {
                Title = trackedDownload?.RemoteMovie?.Release?.Title ?? parsed.ReleaseTitle,
                ImdbId = trackedDownload?.RemoteMovie?.Release?.ImdbId,
                IndexerFlags = flags
            }
        };

        var size = _diskProvider.GetFileSize(file);
        var customFormats = movie == null
            ? []
            : _customFormatCalculationService.ParseCustomFormat(remoteMovie, size);
        var score = movie == null
            ? 0
            : _qualityProfileService
                .GetForMovie(movie)
                .CalculateCustomFormatScore(
                    customFormats.Cast<CustomFormat>().ToList());

        var decision = Evaluate(
            movie,
            file,
            remoteMovie,
            trackedDownload?.DownloadItem,
            customFormats);

        return new MovieManualImportItem
        {
            Path = file,
            RelativePath = basePath.IsNullOrWhiteSpace()
                ? Path.GetFileName(file)
                : basePath.GetRelativePath(file),
            FolderName = basePath.IsNullOrWhiteSpace()
                ? null
                : new DirectoryInfo(basePath).Name,
            Name = Path.GetFileNameWithoutExtension(file),
            Size = size,
            Movie = movie,
            Quality = parsed.Quality,
            Languages = parsed.Languages ?? [],
            ReleaseGroup = parsed.ReleaseGroup,
            Edition = parsed.Edition,
            DownloadId = downloadId,
            CustomFormats = customFormats,
            CustomFormatScore = score,
            IndexerFlags = (int)flags,
            Decision = decision
        };
    }

    private MovieImportDecision Evaluate(
        Movie movie,
        string sourceFile,
        RemoteMovie remoteMovie,
        DownloadClientItem downloadItem,
        IReadOnlyCollection<MovieCustomFormat> customFormats)
    {
        if (movie == null)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.UnknownMovie,
                "Unable to match file to a local Movie");
        }

        var existingFiles = _movieFileService.GetFilesByMovie(movie.Id) ?? [];
        if (existingFiles.Count > 1)
        {
            return MovieImportDecision.Reject(
                MovieImportRejectionReason.MultipleExistingFiles,
                "Movie has multiple tracked files; reconcile the library before manual import");
        }

        return _importDecisionService.Evaluate(
            movie,
            existingFiles.SingleOrDefault(),
            remoteMovie,
            downloadItem,
            sourceFile,
            remoteMovie.ParsedMovieInfo?.Quality,
            customFormats);
    }

    private MovieTrackedDownload BuildTrackedDownload(
        MovieManualImportItem item,
        string downloadId)
    {
        var tracked = GetTrackedDownload(downloadId);

        if (tracked != null)
        {
            tracked.RemoteMovie = BuildRemoteMovie(item, tracked.RemoteMovie?.Release);
            tracked.State = TrackedDownloadState.ImportPending;
            return tracked;
        }

        var title = Path.GetFileNameWithoutExtension(item.Path);

        return new MovieTrackedDownload
        {
            DownloadClient = 0,
            Protocol = DownloadProtocol.Usenet,
            State = TrackedDownloadState.ImportPending,
            IsTrackable = false,
            RemoteMovie = BuildRemoteMovie(item, null),
            DownloadItem = new DownloadClientItem
            {
                DownloadId = downloadId ?? string.Empty,
                Title = title,
                Status = DownloadItemStatus.Completed,
                OutputPath = new OsPath(item.Path),
                DownloadClientInfo = new DownloadClientItemClientInfo
                {
                    Id = 0,
                    Name = "Manual Import",
                    Type = "ManualImport",
                    Protocol = DownloadProtocol.Usenet
                }
            }
        };
    }

    private static RemoteMovie BuildRemoteMovie(
        MovieManualImportItem item,
        ReleaseInfo originalRelease)
    {
        return new RemoteMovie
        {
            Movie = item.Movie,
            ParsedMovieInfo = new ParsedMovieInfo
            {
                MovieTitle = item.Movie?.Title,
                OriginalTitle = item.Movie?.OriginalTitle,
                ReleaseTitle = Path.GetFileNameWithoutExtension(item.Path),
                Quality = item.Quality,
                Languages = item.Languages ?? [],
                ReleaseGroup = item.ReleaseGroup,
                Edition = item.Edition,
                Year = item.Movie?.Year ?? 0,
                ImdbId = item.Movie?.ImdbId
            },
            Languages = item.Languages ?? [],
            Release = new ReleaseInfo
            {
                Title = originalRelease?.Title ?? Path.GetFileNameWithoutExtension(item.Path),
                ImdbId = originalRelease?.ImdbId ?? item.Movie?.ImdbId,
                IndexerFlags = (IndexerFlags)item.IndexerFlags
            },
            CustomFormats = item.CustomFormats.Cast<CustomFormat>().ToList(),
            CustomFormatScore = item.CustomFormatScore
        };
    }

    private MovieTrackedDownload GetTrackedDownload(string downloadId)
    {
        return downloadId.IsNullOrWhiteSpace()
            ? null
            : _trackedDownloadService.Find(downloadId);
    }

    private MovieManualImportItem MapExistingFile(Movie movie, MovieFile movieFile)
    {
        var path = GetAbsolutePath(movie, movieFile);
        var customFormats = _customFormatCalculationService.ParseCustomFormat(
            movieFile,
            movie);

        return new MovieManualImportItem
        {
            Path = path,
            RelativePath = movieFile.RelativePath,
            FolderName = new DirectoryInfo(movie.Path).Name,
            Name = Path.GetFileNameWithoutExtension(path),
            Size = movieFile.Size,
            Movie = movie,
            MovieFileId = movieFile.Id,
            Quality = movieFile.Quality,
            Edition = movieFile.Edition,
            CustomFormats = customFormats,
            CustomFormatScore = _qualityProfileService
                .GetForMovie(movie)
                .CalculateCustomFormatScore(
                    customFormats.Cast<CustomFormat>().ToList()),
            Decision = MovieImportDecision.Accept()
        };
    }

    private string GetAbsolutePath(MovieFile movieFile)
    {
        var movie = _movieService.GetMovie(movieFile.MovieId);
        return GetAbsolutePath(movie, movieFile);
    }

    private static string GetAbsolutePath(Movie movie, MovieFile movieFile)
    {
        return movieFile.Path.IsNotNullOrWhiteSpace()
            ? movieFile.Path
            : Path.Combine(movie.Path, movieFile.RelativePath);
    }
}
