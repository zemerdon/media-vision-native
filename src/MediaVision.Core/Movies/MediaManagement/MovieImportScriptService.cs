using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Common.Processes;
using MediaVision.Core.Configuration;
using MediaVision.Core.Download;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Tags;
using NLog;

namespace MediaVision.Core.Movies.MediaManagement
{
    public interface IMovieImportScriptService
    {
        ScriptImportInfo TryImport(
            string sourcePath,
            string destinationFilePath,
            Movie movie,
            MovieFile movieFile,
            DownloadClientItem downloadItem,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            int customFormatScore,
            TransferMode mode);
    }

    public class MovieImportScriptService : IMovieImportScriptService
    {
        private static readonly Regex OutputRegex = new(
            @"^(?:\[(?:(?<mediaFile>MediaFile)|(?<extraFile>ExtraFile))\]\s?(?<fileName>.+)|(?<preventExtraImport>\[PreventExtraImport\])|\[MoveStatus\]\s?(?:(?<deferMove>DeferMove)|(?<moveComplete>MoveComplete)|(?<renameRequested>RenameRequested)))$",
            RegexOptions.Compiled);

        private readonly IProcessProvider _processProvider;
        private readonly IMovieMediaManagementConfigService _configService;
        private readonly IConfigFileProvider _configFileProvider;

        // ApplicationUrl is shell-level state. Do not read Series operational
        // settings from this legacy shared configuration service.
        private readonly IConfigService _shellConfigService;
        private readonly IMovieTagService _movieTagService;
        private readonly IVideoFileInfoReader _videoFileInfoReader;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public MovieImportScriptService(
            IProcessProvider processProvider,
            IMovieMediaManagementConfigService configService,
            IConfigFileProvider configFileProvider,
            IConfigService shellConfigService,
            IMovieTagService movieTagService,
            IVideoFileInfoReader videoFileInfoReader,
            IDiskProvider diskProvider,
            Logger logger)
        {
            _processProvider = processProvider;
            _configService = configService;
            _configFileProvider = configFileProvider;
            _shellConfigService = shellConfigService;
            _movieTagService = movieTagService;
            _videoFileInfoReader = videoFileInfoReader;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        public ScriptImportInfo TryImport(
            string sourcePath,
            string destinationFilePath,
            Movie movie,
            MovieFile movieFile,
            DownloadClientItem downloadItem,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            int customFormatScore,
            TransferMode mode)
        {
            var config = _configService.GetConfig() ??
                         MovieMediaManagementConfig.Default;

            if (!config.UseScriptImport)
            {
                return new ScriptImportInfo(
                    new List<string>(),
                    null,
                    ScriptImportDecision.DeferMove,
                    true);
            }

            if (config.ScriptImportPath.IsNullOrWhiteSpace())
            {
                throw new ScriptImportException(
                    "Movie script import is enabled but no script path is configured.");
            }

            var qualityName = movieFile.Quality == null
                ? string.Empty
                : movieFile.Quality.Quality.Name;
            var qualityVersion = movieFile.Quality?.Revision?.Version.ToString() ??
                                 string.Empty;
            var movieTags = movie.Tags == null || movie.Tags.Count == 0
                ? new List<string>()
                : _movieTagService.GetTags(movie.Tags)
                    .Select(tag => tag.Label)
                    .ToList();

            var mediaInfo = movieFile.MediaInfo;

            if (mediaInfo == null)
            {
                try
                {
                    mediaInfo = _videoFileInfoReader.GetMediaInfo(sourcePath);
                }
                catch (Exception ex)
                {
                    _logger.Debug(
                        ex,
                        "Unable to read Movie MediaInfo for script context: {0}",
                        sourcePath);
                }
            }

            var audioStream = mediaInfo?.PrimaryAudioStream;
            var audioLanguages = mediaInfo?.AudioStreams?
                .Select(stream => stream.Language)
                .Where(language => language.IsNotNullOrWhiteSpace())
                .Distinct()
                .ToList() ?? new List<string>();
            var subtitleLanguages = mediaInfo?.SubtitleStreams?
                .Select(stream => stream.Language)
                .Where(language => language.IsNotNullOrWhiteSpace())
                .Distinct()
                .ToList() ?? new List<string>();

            var environmentVariables = new StringDictionary
            {
                ["MediaVision_SourcePath"] = sourcePath,
                ["MediaVision_DestinationPath"] = destinationFilePath,
                ["MediaVision_InstanceName"] = _configFileProvider.InstanceName,
                ["MediaVision_ApplicationUrl"] = _shellConfigService.ApplicationUrl,
                ["MediaVision_TransferMode"] = mode.ToString(),
                ["MediaVision_Movie_Id"] = movie.Id.ToString(),
                ["MediaVision_Movie_Title"] = movie.Title ?? string.Empty,
                ["MediaVision_Movie_Year"] = movie.Year.ToString(),
                ["MediaVision_Movie_Path"] = movie.Path ?? string.Empty,
                ["MediaVision_Movie_TmdbId"] = movie.TmdbId.ToString(),
                ["MediaVision_Movie_ImdbId"] = movie.ImdbId ?? string.Empty,
                ["MediaVision_Movie_OriginalLanguage"] = string.Empty,
                ["MediaVision_Movie_Genres"] = string.Join("|", movie.Genres ?? new List<string>()),
                ["MediaVision_Movie_In_Cinemas_Date"] = string.Empty,
                ["MediaVision_Movie_Physical_Release_Date"] = string.Empty,
                ["MediaVision_Movie_Overview"] = movie.Overview ?? string.Empty,
                ["MediaVision_Movie_Tags"] = string.Join("|", movieTags),
                ["MediaVision_MovieFile_Id"] = movieFile.Id.ToString(),
                ["MediaVision_MovieFile_RelativePath"] = movieFile.RelativePath ?? string.Empty,
                ["MediaVision_MovieFile_Path"] = destinationFilePath,
                ["MediaVision_MovieFile_Quality"] = qualityName,
                ["MediaVision_MovieFile_QualityVersion"] = qualityVersion,
                ["MediaVision_MovieFile_ReleaseGroup"] = movieFile.ReleaseGroup ?? string.Empty,
                ["MediaVision_MovieFile_SceneName"] = string.Empty,
                ["MediaVision_Download_Client"] = downloadItem?.DownloadClientInfo?.Name ?? string.Empty,
                ["MediaVision_Download_Client_Type"] = downloadItem?.DownloadClientInfo?.Type ?? string.Empty,
                ["MediaVision_Download_Id"] = downloadItem?.DownloadId ?? string.Empty,
                ["MediaVision_MovieFile_MediaInfo_AudioChannels"] =
                    MediaInfoFormatter.FormatAudioChannels(audioStream).ToString(),
                ["MediaVision_MovieFile_MediaInfo_AudioCodec"] =
                    MediaInfoFormatter.FormatAudioCodec(audioStream, null),
                ["MediaVision_MovieFile_MediaInfo_AudioLanguages"] =
                    string.Join(" / ", audioLanguages),
                ["MediaVision_MovieFile_MediaInfo_Languages"] =
                    string.Join(" / ", audioLanguages),
                ["MediaVision_MovieFile_MediaInfo_Height"] =
                    mediaInfo?.Height.ToString() ?? string.Empty,
                ["MediaVision_MovieFile_MediaInfo_Width"] =
                    mediaInfo?.Width.ToString() ?? string.Empty,
                ["MediaVision_MovieFile_MediaInfo_Subtitles"] =
                    string.Join(" / ", subtitleLanguages),
                ["MediaVision_MovieFile_MediaInfo_VideoCodec"] =
                    MediaInfoFormatter.FormatVideoCodec(mediaInfo, null),
                ["MediaVision_MovieFile_MediaInfo_VideoDynamicRangeType"] =
                    mediaInfo == null
                        ? string.Empty
                        : MediaInfoFormatter.FormatVideoDynamicRangeType(mediaInfo),
                ["MediaVision_MovieFile_CustomFormat"] = string.Join("|", customFormats?.Select(format => format.Name) ?? Enumerable.Empty<string>()),
                ["MediaVision_MovieFile_CustomFormatScore"] = customFormatScore.ToString()
            };

            // StringDictionary normalizes keys to lowercase. Match the
            // Media Vision prefix case-insensitively, then expose Radarr
            // aliases only as script-compatibility identifiers.
            foreach (var key in environmentVariables.Keys
                         .Cast<string>()
                         .Where(key => key.StartsWith(
                             "MediaVision_",
                             StringComparison.OrdinalIgnoreCase))
                         .ToList())
            {
                var radarrKey = string.Concat(
                    "Radarr_",
                    key.AsSpan("MediaVision_".Length));
                environmentVariables[radarrKey] =
                    environmentVariables[key];
            }

            _logger.Debug(
                "Executing Movie import script: {0}",
                config.ScriptImportPath);

            var processOutput = _processProvider.StartAndCapture(
                config.ScriptImportPath,
                $"\"{sourcePath}\" \"{destinationFilePath}\"",
                environmentVariables);

            _logger.Debug(
                "Movie import script output: \r\n{0}",
                string.Join("\r\n", processOutput.Lines));

            if (processOutput.ExitCode != 0)
            {
                throw new ScriptImportException(
                    "Movie import script exited with non-zero exit code: {0}",
                    processOutput.ExitCode);
            }

            return ProcessOutput(processOutput.Lines);
        }

        private ScriptImportInfo ProcessOutput(
            List<ProcessOutputLine> processOutputLines)
        {
            var possibleExtraFiles = new List<string>();
            string mediaFile = null;
            var decision = ScriptImportDecision.MoveComplete;
            var importExtraFiles = true;

            foreach (var line in processOutputLines)
            {
                var match = OutputRegex.Match(line.Content);

                if (match.Groups["mediaFile"].Success)
                {
                    if (mediaFile != null)
                    {
                        throw new ScriptImportException(
                            "Movie import script output contains multiple media files. Only one media file can be returned.");
                    }

                    mediaFile = match.Groups["fileName"].Value;

                    if (!MediaFileExtensions.Extensions.Contains(
                            Path.GetExtension(mediaFile)))
                    {
                        throw new ScriptImportException(
                            "Movie import script output contains invalid media file: {0}",
                            mediaFile);
                    }

                    if (!_diskProvider.FileExists(mediaFile))
                    {
                        throw new ScriptImportException(
                            "Movie import script output contains non-existent media file: {0}",
                            mediaFile);
                    }
                }
                else if (match.Groups["extraFile"].Success)
                {
                    var fileName = match.Groups["fileName"].Value;

                    if (!_diskProvider.FileExists(fileName))
                    {
                        _logger.Warn(
                            "Movie import script output contains non-existent possible extra file: {0}",
                            fileName);
                        continue;
                    }

                    possibleExtraFiles.Add(fileName);
                }
                else if (match.Groups["moveComplete"].Success)
                {
                    decision = ScriptImportDecision.MoveComplete;
                }
                else if (match.Groups["renameRequested"].Success)
                {
                    decision = ScriptImportDecision.RenameRequested;
                }
                else if (match.Groups["deferMove"].Success)
                {
                    decision = ScriptImportDecision.DeferMove;
                }
                else if (match.Groups["preventExtraImport"].Success)
                {
                    importExtraFiles = false;
                }
            }

            return new ScriptImportInfo(
                possibleExtraFiles,
                mediaFile,
                decision,
                importExtraFiles);
        }
    }
}
