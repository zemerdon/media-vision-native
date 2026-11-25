using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Parser;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Organizer
{
    public interface IMovieFileNameBuilder
    {
        string GetMovieFolder(Movie movie, MovieNamingConfig namingConfig = null);
        string BuildFileName(Movie movie, MovieFile movieFile, MovieNamingConfig namingConfig = null);
        string BuildFileName(Movie movie, string sourceFilePath, QualityModel quality, MovieNamingConfig namingConfig = null);
        string BuildFileName(Movie movie, string sourceFilePath, QualityModel quality, MovieNamingConfig namingConfig, string edition);
        string BuildFileName(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            MovieNamingConfig namingConfig,
            string edition,
            IReadOnlyCollection<MovieCustomFormat> customFormats);
    }

    public class MovieFileNameBuilder : IMovieFileNameBuilder
    {
        private const string InvalidCustomFormatColonMarker = "MVINVALIDCUSTOMFORMATCOLONMARKER";
        private const string MediaInfoVideoDynamicRangeToken = "MediaInfo VideoDynamicRange";
        private const string MediaInfoVideoDynamicRangeTypeToken = "MediaInfo VideoDynamicRangeType";
        private const string MediaInfo3DToken = "MediaInfo 3D";
        private const string TokenPrefixAffixCharacters = "- ._[(";
        private const string TokenSuffixAffixCharacters = "- ._)]";

        private static readonly Regex TitlePrefixRegex = new(
            @"^(The|An|A) (.*?)((?: *\([^)]+\))*)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex NamingCleanRemoveCharsRegex = new(
            @"(?<=\s)(,|<|>|\/|\\|;|:|'|""|\||`|’|~|!|\?|@|$|%|^|\*|-|_|=){1}(?=\s)|('|`|’|:|\?|,)(?=(?:(?:s|m|t|ve|ll|d|re)\s)|\s|$)|(\(|\)|\[|\]|\{|\})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex NamingCleanReplaceCharsRegex = new(
            @"[\/]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ReservedDeviceNamesRegex = new(
            @"^(?:aux|com[1-9]|con|lpt[1-9]|nul|prn)\.",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex EmptyImdbTagRegex = new(
            @"\{+imdb(?:id)?-\}+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex EmptyTmdbTagRegex = new(
            @"\{+tmdb(?:id)?-\}+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex EmptyEditionWrapperRegex = new(
            @"\{+(?:edition-)?\{Edition[- ._]Tags(?::-?\d+)?\}\}+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex InvalidCustomFormatsFilterRegex = new(
            @"\{Custom[- ._]Formats:(?:-)?\}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TokenRegex = new(
            @"\{(?<token>[^{}]+)\}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> TruncatableMovieTokens = new(
            FileNameBuilderTokenEqualityComparer.Instance)
        {
            "Movie Title",
            "Movie CleanTitle",
            "Movie TitleThe",
            "Movie CleanTitleThe",
            "Movie OriginalTitle",
            "Movie CleanOriginalTitle",
            "Movie Collection",
            "Movie CollectionThe",
            "Movie CleanCollectionThe",
            "Edition Tags",
            "Release Group"
        };

        private static readonly IReadOnlyDictionary<string, int> MinimumMediaInfoSchemaRevisions =
            new Dictionary<string, int>(FileNameBuilderTokenEqualityComparer.Instance)
            {
                [MediaInfoVideoDynamicRangeToken] = 5,
                [MediaInfoVideoDynamicRangeTypeToken] = 13,
                [MediaInfo3DToken] = 15
            };

        private static readonly string[] BadCharacters = ["\\", "/", "<", ">", "?", "*", "|", "\""];
        private static readonly string[] GoodCharacters = ["+", "+", "", "", "!", "-", "", ""];

        private readonly IMovieNamingConfigService _namingConfigService;
        private readonly IMovieCustomFormatService _movieCustomFormatService;
        private readonly IMovieUpdateMediaInfo _mediaInfoUpdater;

        public MovieFileNameBuilder(
            IMovieNamingConfigService namingConfigService,
            IMovieCustomFormatService movieCustomFormatService,
            IMovieUpdateMediaInfo mediaInfoUpdater)
        {
            _namingConfigService = namingConfigService;
            _movieCustomFormatService = movieCustomFormatService;
            _mediaInfoUpdater = mediaInfoUpdater;
        }

        public string GetMovieFolder(Movie movie, MovieNamingConfig namingConfig = null)
        {
            namingConfig ??= _namingConfigService.GetConfig();

            if (namingConfig.MovieFolderFormat.IsNullOrWhiteSpace())
            {
                throw new NamingFormatException("Movie folder format cannot be empty");
            }

            return BuildPattern(
                namingConfig.MovieFolderFormat,
                movie,
                null,
                null,
                null,
                null,
                null,
                null,
                namingConfig,
                true);
        }

        public string BuildFileName(
            Movie movie,
            MovieFile movieFile,
            MovieNamingConfig namingConfig = null)
        {
            namingConfig ??= _namingConfigService.GetConfig();

            if (namingConfig.RenameMovies &&
                namingConfig.StandardMovieFormat.IsNotNullOrWhiteSpace())
            {
                UpdateMediaInfoIfNeeded(
                    namingConfig.StandardMovieFormat,
                    movieFile,
                    movie);
            }

            var sourceFilePath = movieFile.OriginalFilePath.IsNotNullOrWhiteSpace()
                ? movieFile.OriginalFilePath
                : movieFile.Path.IsNotNullOrWhiteSpace()
                    ? movieFile.Path
                    : movieFile.RelativePath;
            IReadOnlyCollection<MovieCustomFormat> customFormats =
                movieFile.CustomFormatIds?.Any() == true
                    ? _movieCustomFormatService.GetByIds(movieFile.CustomFormatIds)
                    : Array.Empty<MovieCustomFormat>();

            return BuildFileNameInternal(
                movie,
                sourceFilePath,
                movieFile.Quality,
                namingConfig,
                movieFile.Edition,
                customFormats,
                movieFile.MediaInfo,
                movieFile.SourceTitle,
                movieFile.ReleaseGroup);
        }

        public string BuildFileName(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            MovieNamingConfig namingConfig = null)
        {
            return BuildFileName(
                movie,
                sourceFilePath,
                quality,
                namingConfig,
                null,
                null);
        }

        public string BuildFileName(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            MovieNamingConfig namingConfig,
            string edition)
        {
            return BuildFileName(
                movie,
                sourceFilePath,
                quality,
                namingConfig,
                edition,
                null);
        }

        public string BuildFileName(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            MovieNamingConfig namingConfig,
            string edition,
            IReadOnlyCollection<MovieCustomFormat> customFormats)
        {
            return BuildFileNameInternal(
                movie,
                sourceFilePath,
                quality,
                namingConfig,
                edition,
                customFormats,
                null,
                null);
        }

        private string BuildFileNameInternal(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            MovieNamingConfig namingConfig,
            string edition,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            MediaInfoModel mediaInfo,
            string sourceTitle,
            string releaseGroup = null)
        {
            namingConfig ??= _namingConfigService.GetConfig();

            if (!namingConfig.RenameMovies)
            {
                var preservedTitle = sourceTitle.IsNotNullOrWhiteSpace()
                    ? sourceTitle
                    : Path.GetFileNameWithoutExtension(sourceFilePath);

                // qBittorrent can report the source filename (including its
                // container extension) as the release title. The path builder
                // appends the extension separately, so strip a matching suffix.
                var sourceExtension = Path.GetExtension(sourceFilePath);

                if (sourceTitle.IsNotNullOrWhiteSpace() &&
                    sourceExtension.IsNotNullOrWhiteSpace() &&
                    preservedTitle.EndsWith(sourceExtension, StringComparison.OrdinalIgnoreCase))
                {
                    preservedTitle = preservedTitle[..^sourceExtension.Length];
                }

                return CleanComponent(preservedTitle, namingConfig);
            }

            if (namingConfig.StandardMovieFormat.IsNullOrWhiteSpace())
            {
                throw new NamingFormatException("Standard Movie format cannot be empty");
            }

            return BuildPattern(
                namingConfig.StandardMovieFormat,
                movie,
                sourceFilePath,
                quality,
                edition,
                customFormats,
                mediaInfo,
                sourceTitle,
                namingConfig,
                false,
                releaseGroup);
        }

        private void UpdateMediaInfoIfNeeded(
            string pattern,
            MovieFile movieFile,
            Movie movie)
        {
            if (movie.Path.IsNullOrWhiteSpace())
            {
                return;
            }

            var schemaRevision = movieFile.MediaInfo?.SchemaRevision ?? 0;
            var shouldUpdateMediaInfo = TokenRegex.Matches(pattern)
                .Cast<Match>()
                .Select(match => GetCoreTokenName(match.Groups["token"].Value))
                .Any(token =>
                    MinimumMediaInfoSchemaRevisions.TryGetValue(
                        token,
                        out var minimumRevision) &&
                    schemaRevision < minimumRevision);

            if (shouldUpdateMediaInfo)
            {
                _mediaInfoUpdater.Update(movieFile, movie);
            }
        }

        private static string BuildPattern(
            string pattern,
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            string edition,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            MediaInfoModel mediaInfo,
            string sourceTitle,
            MovieNamingConfig namingConfig,
            bool folder,
            string releaseGroup = null)
        {
            var originalFileName = sourceFilePath.IsNullOrWhiteSpace()
                ? string.Empty
                : Path.GetFileNameWithoutExtension(sourceFilePath);
            var hasMultipleTokens = TokenRegex.Matches(pattern).Count > 1;
            var originalFileNameToken = hasMultipleTokens
                ? string.Empty
                : originalFileName;
            var originalTitle = sourceTitle.IsNotNullOrWhiteSpace()
                ? sourceTitle
                : originalFileNameToken;
            var qualityTitle = quality?.Quality?.Name ?? Quality.Unknown.Name;
            var qualityProper = quality?.Revision?.Version > 1 ? "Proper" : string.Empty;
            var qualityReal = quality?.Revision?.Real > 0 ? "REAL" : string.Empty;
            var editionToken = FormatEditionToken(edition);

            var values = new Dictionary<string, string>(FileNameBuilderTokenEqualityComparer.Instance)
            {
                ["Movie Title"] = movie.Title ?? string.Empty,
                ["Movie TitleThe"] = TitleThe(movie.Title),
                ["Movie CleanTitle"] = CleanNamingTitle(movie.Title),
                ["Movie CleanTitleThe"] = CleanNamingTitleThe(movie.Title),
                ["Movie TitleFirstCharacter"] = TitleFirstCharacter(movie.Title),
                ["Movie OriginalTitle"] = movie.OriginalTitle ?? string.Empty,
                ["Movie CleanOriginalTitle"] = CleanNamingTitle(movie.OriginalTitle ?? string.Empty),
                ["Movie Certification"] = movie.Certification ?? string.Empty,
                ["Movie Collection"] = movie.CollectionTitle ?? string.Empty,
                ["Movie CollectionThe"] = TitleThe(movie.CollectionTitle),
                ["Movie CleanCollectionThe"] = CleanNamingTitleThe(movie.CollectionTitle),
                ["Release Year"] = movie.Year > 0 ? movie.Year.ToString() : string.Empty,
                ["IMDb Id"] = movie.ImdbId ?? string.Empty,
                ["ImdbId"] = movie.ImdbId ?? string.Empty,
                ["TmdbId"] = movie.TmdbId > 0 ? movie.TmdbId.ToString() : string.Empty,
                ["Quality Full"] = $"{qualityTitle} {qualityProper} {qualityReal}",
                ["Quality Title"] = qualityTitle,
                ["Quality Proper"] = qualityProper,
                ["Quality Real"] = qualityReal,
                ["Edition Tags"] = editionToken,
                ["Edition"] = editionToken,
                ["Release Group"] = releaseGroup ?? string.Empty,
                ["Original Filename"] = originalFileNameToken,
                ["Original Title"] = originalTitle
            };

            var splitPatterns = pattern.Split(
                ['\\', '/'],
                StringSplitOptions.RemoveEmptyEntries);

            var components = new List<string>();

            foreach (var splitPattern in splitPatterns)
            {
                var componentPattern =
                    !folder && edition.IsNullOrWhiteSpace()
                        ? EmptyEditionWrapperRegex.Replace(splitPattern, string.Empty)
                        : splitPattern;
                componentPattern = InvalidCustomFormatsFilterRegex.Replace(
                    componentPattern,
                    match => match.Value.Replace(
                        ":",
                        InvalidCustomFormatColonMarker));
                var component = TokenRegex.Replace(
                    componentPattern,
                    match =>
                    {
                        var token = match.Groups["token"].Value;

                        if (TryGetAffixedTokenValue(
                                token,
                                movie,
                                values,
                                mediaInfo,
                                originalFileName,
                                customFormats,
                                out var value))
                        {
                            return value;
                        }

                        if (TryGetTokenValue(
                                token,
                                movie,
                                values,
                                mediaInfo,
                                originalFileName,
                                customFormats,
                                out value))
                        {
                            return ApplyTokenFormatting(token, value);
                        }

                        return match.Value;
                    });

                component = RemoveEmptyIdTags(component, movie);
                component = CleanComponent(component, namingConfig);
                component = ReplaceReservedDeviceNames(component);
                component = Regex.Replace(component, @"([- ._])\1+", match => match.Value[0].ToString());
                component = component.Trim(' ', '.', '-', '_');
                component = component.Replace("{ellipsis}", "...");
                component = component.Replace(
                    InvalidCustomFormatColonMarker,
                    ":");

                if (component.IsNotNullOrWhiteSpace())
                {
                    components.Add(component);
                }
            }

            if (components.Count == 0)
            {
                throw new NamingFormatException(folder ? "Movie folder format produced an empty path" : "Movie format produced an empty filename");
            }

            return Path.Combine(components.ToArray());
        }

        private static string GetCoreTokenName(string token)
        {
            var prefixLength = 0;

            while (prefixLength < token.Length &&
                   TokenPrefixAffixCharacters.IndexOf(token[prefixLength]) >= 0)
            {
                prefixLength++;
            }

            var suffixStart = token.Length;

            while (suffixStart > prefixLength &&
                   TokenSuffixAffixCharacters.IndexOf(token[suffixStart - 1]) >= 0)
            {
                suffixStart--;
            }

            var coreToken = token.Substring(prefixLength, suffixStart - prefixLength);
            var formatterIndex = coreToken.IndexOf(':');

            return formatterIndex >= 0
                ? coreToken.Substring(0, formatterIndex)
                : coreToken;
        }

        private static bool TryGetLocalizedMovieTitleToken(
            string token,
            Movie movie,
            out string value)
        {
            var separatorIndex = token.IndexOf(':');

            if (separatorIndex < 0)
            {
                value = null;
                return false;
            }

            var tokenName = token.Substring(0, separatorIndex);
            var languageFilter = token.Substring(separatorIndex + 1);

            if (languageFilter.IsNullOrWhiteSpace() ||
                int.TryParse(
                    languageFilter,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out _))
            {
                value = null;
                return false;
            }

            var isMovieTitle = TokenNameEquals(tokenName, "Movie Title");
            var isCleanMovieTitle =
                TokenNameEquals(tokenName, "Movie CleanTitle");
            var isFirstCharacter =
                TokenNameEquals(tokenName, "Movie TitleFirstCharacter");

            if (!isMovieTitle && !isCleanMovieTitle && !isFirstCharacter)
            {
                value = null;
                return false;
            }

            var localizedTitle = GetLocalizedMovieTitle(
                movie,
                languageFilter);

            if (isCleanMovieTitle)
            {
                value = CleanNamingTitle(localizedTitle);
            }
            else if (isFirstCharacter)
            {
                value = TitleFirstCharacter(localizedTitle);
            }
            else
            {
                value = localizedTitle;
            }

            return true;
        }

        private static string GetLocalizedMovieTitle(
            Movie movie,
            string languageFilter)
        {
            var alternateTitles =
                movie.AlternateTitles ?? new List<MovieAlternateTitle>();

            foreach (var requestedLanguage in languageFilter.Split(
                         '|',
                         StringSplitOptions.RemoveEmptyEntries))
            {
                var normalizedRequestedLanguage =
                    NormalizeMovieTitleLanguageCode(requestedLanguage);

                if (normalizedRequestedLanguage.IsNullOrWhiteSpace())
                {
                    continue;
                }

                var alternateTitle = alternateTitles
                    .Where(alternate =>
                        alternate != null &&
                        alternate.Title.IsNotNullOrWhiteSpace() &&
                        NormalizeMovieTitleLanguageCode(
                            alternate.Language) ==
                        normalizedRequestedLanguage)
                    .OrderByDescending(alternate =>
                        string.Equals(
                            alternate.Types,
                            "translation",
                            StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(alternate =>
                        string.Equals(
                            alternate.Types,
                            "imdbDisplay",
                            StringComparison.OrdinalIgnoreCase))
                    .ThenBy(alternate => alternate.Ordering)
                    .FirstOrDefault();

                if (alternateTitle != null)
                {
                    return alternateTitle.Title.Trim();
                }

                var requestedRegion =
                    NormalizeMovieTitleRegionCode(requestedLanguage);

                if (requestedRegion.IsNullOrWhiteSpace())
                {
                    continue;
                }

                alternateTitle = alternateTitles
                    .Where(alternate =>
                        alternate != null &&
                        alternate.Title.IsNotNullOrWhiteSpace() &&
                        NormalizeMovieTitleLanguageCode(
                            alternate.Language).IsNullOrWhiteSpace() &&
                        string.Equals(
                            alternate.Region?.Trim(),
                            requestedRegion,
                            StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(alternate =>
                        string.Equals(
                            alternate.Types,
                            "imdbDisplay",
                            StringComparison.OrdinalIgnoreCase))
                    .ThenBy(alternate => alternate.Ordering)
                    .FirstOrDefault();

                if (alternateTitle != null)
                {
                    return alternateTitle.Title.Trim();
                }
            }

            return movie.Title ?? string.Empty;
        }

        private static string NormalizeMovieTitleLanguageCode(string value)
        {
            if (value.IsNullOrWhiteSpace())
            {
                return null;
            }

            var trimmed = value.Trim();
            var knownLanguage = IsoLanguages.Find(trimmed);

            if (knownLanguage != null)
            {
                return knownLanguage.TwoLetterCode.ToLowerInvariant();
            }

            try
            {
                return new CultureInfo(trimmed)
                    .TwoLetterISOLanguageName
                    .ToLowerInvariant();
            }
            catch (CultureNotFoundException)
            {
                return trimmed.Split('-')[0].ToLowerInvariant();
            }
        }

        private static string NormalizeMovieTitleRegionCode(
            string value)
        {
            if (value.IsNullOrWhiteSpace())
            {
                return null;
            }

            var trimmed = value.Trim();

            try
            {
                var culture = new CultureInfo(trimmed);

                if (!culture.IsNeutralCulture)
                {
                    var region = new RegionInfo(culture.Name);
                    return region.TwoLetterISORegionName.ToUpperInvariant();
                }
            }
            catch (CultureNotFoundException)
            {
            }

            if (trimmed.Length == 2 &&
                trimmed.All(char.IsLetter))
            {
                return trimmed.ToUpperInvariant();
            }

            var separatorIndex = trimmed.LastIndexOf('-');

            if (separatorIndex >= 0 &&
                trimmed.Length - separatorIndex - 1 == 2)
            {
                return trimmed.Substring(separatorIndex + 1)
                              .ToUpperInvariant();
            }

            return null;
        }

        private static bool TryGetValueToken(
            string token,
            IReadOnlyDictionary<string, string> values,
            out string value)
        {
            if (values.TryGetValue(token, out value))
            {
                return true;
            }

            var formatterIndex = token.IndexOf(':');

            if (formatterIndex < 0)
            {
                value = null;
                return false;
            }

            var tokenName = token.Substring(0, formatterIndex);
            var formatter = token.Substring(formatterIndex + 1);

            if (!TruncatableMovieTokens.Contains(tokenName) ||
                !int.TryParse(
                    formatter,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var maxLength) ||
                !values.TryGetValue(tokenName, out value))
            {
                value = null;
                return false;
            }

            value = TruncateTokenValue(value, maxLength);
            return true;
        }

        private static bool TryGetTokenValue(
            string token,
            Movie movie,
            IReadOnlyDictionary<string, string> values,
            MediaInfoModel mediaInfo,
            string originalFileName,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            out string value)
        {
            return TryGetLocalizedMovieTitleToken(token, movie, out value) ||
                   TryGetValueToken(token, values, out value) ||
                   TryGetMediaInfoToken(
                       token,
                       mediaInfo,
                       originalFileName,
                       out value) ||
                   TryGetCustomFormatToken(
                       token,
                       customFormats,
                       out value);
        }

        private static bool TryGetAffixedTokenValue(
            string token,
            Movie movie,
            IReadOnlyDictionary<string, string> values,
            MediaInfoModel mediaInfo,
            string originalFileName,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            out string value)
        {
            var prefixLength = 0;

            while (prefixLength < token.Length &&
                   TokenPrefixAffixCharacters.IndexOf(token[prefixLength]) >= 0)
            {
                prefixLength++;
            }

            var suffixStart = token.Length;

            while (suffixStart > prefixLength &&
                   TokenSuffixAffixCharacters.IndexOf(token[suffixStart - 1]) >= 0)
            {
                suffixStart--;
            }

            if (prefixLength == 0 && suffixStart == token.Length)
            {
                value = null;
                return false;
            }

            var coreToken = token.Substring(
                prefixLength,
                suffixStart - prefixLength);

            if (coreToken.IsNullOrWhiteSpace() ||
                !TryGetTokenValue(
                    coreToken,
                    movie,
                    values,
                    mediaInfo,
                    originalFileName,
                    customFormats,
                    out var coreValue))
            {
                value = null;
                return false;
            }

            var formattedValue = ApplyTokenFormatting(
                    coreToken,
                    coreValue)
                .Trim();

            if (formattedValue.IsNullOrWhiteSpace())
            {
                value = string.Empty;
                return true;
            }

            value = string.Concat(
                token.AsSpan(0, prefixLength),
                formattedValue.AsSpan(),
                token.AsSpan(suffixStart));
            return true;
        }

        private static string TruncateTokenValue(string value, int maxLength)
        {
            if (value.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            if (maxLength == 0 || value.Length <= Math.Abs(maxLength))
            {
                return value;
            }

            if (maxLength < 0)
            {
                return $"{{ellipsis}}{value.Reverse().Truncate(Math.Abs(maxLength) - 3).TrimEnd(' ', '.').Reverse()}";
            }

            return $"{value.Truncate(maxLength - 3).TrimEnd(' ', '.')}{{ellipsis}}";
        }

        private static string ApplyTokenFormatting(string token, string value)
        {
            value ??= string.Empty;

            var filterIndex = token.IndexOf(':');
            var tokenName = filterIndex >= 0
                ? token.Substring(0, filterIndex)
                : token;
            var letters = tokenName.Where(char.IsLetter).ToList();

            if (letters.Count > 0 && letters.All(char.IsLower))
            {
                value = value.ToLowerInvariant();
            }
            else if (letters.Count > 0 && letters.All(char.IsUpper))
            {
                value = value.ToUpperInvariant();
            }

            var separatorMatch = Regex.Match(
                tokenName,
                @"[- ._]+",
                RegexOptions.CultureInvariant);

            if (separatorMatch.Success &&
                separatorMatch.Value != " ")
            {
                value = value.Replace(" ", separatorMatch.Value);
            }

            return value;
        }

        private static bool TokenNameEquals(string tokenName, string expected)
        {
            return FileNameBuilderTokenEqualityComparer.Instance.Equals(
                tokenName,
                expected);
        }

        private static bool TryGetMediaInfoToken(
            string token,
            MediaInfoModel mediaInfo,
            string sceneName,
            out string value)
        {
            var separatorIndex = token.IndexOf(':');
            var tokenName = separatorIndex >= 0
                ? token.Substring(0, separatorIndex)
                : token;
            var filter = separatorIndex >= 0
                ? token.Substring(separatorIndex + 1)
                : null;

            var recognized =
                TokenNameEquals(tokenName, "MediaInfo Video") ||
                TokenNameEquals(tokenName, "MediaInfo VideoCodec") ||
                TokenNameEquals(tokenName, "MediaInfo VideoBitDepth") ||
                TokenNameEquals(tokenName, MediaInfo3DToken) ||
                TokenNameEquals(tokenName, "MediaInfo VideoDynamicRange") ||
                TokenNameEquals(tokenName, "MediaInfo VideoDynamicRangeType") ||
                TokenNameEquals(tokenName, "MediaInfo Audio") ||
                TokenNameEquals(tokenName, "MediaInfo AudioCodec") ||
                TokenNameEquals(tokenName, "MediaInfo AudioChannels") ||
                TokenNameEquals(tokenName, "MediaInfo AudioLanguages") ||
                TokenNameEquals(tokenName, "MediaInfo AudioLanguagesAll") ||
                TokenNameEquals(tokenName, "MediaInfo SubtitleLanguages") ||
                TokenNameEquals(tokenName, "MediaInfo SubtitleLanguagesAll") ||
                TokenNameEquals(tokenName, "MediaInfo Simple") ||
                TokenNameEquals(tokenName, "MediaInfo Full");

            if (!recognized)
            {
                value = null;
                return false;
            }

            if (mediaInfo == null)
            {
                value = string.Empty;
                return true;
            }

            var videoCodec =
                MediaInfoFormatter.FormatVideoCodec(mediaInfo, sceneName) ??
                string.Empty;
            var audioCodec =
                MediaInfoFormatter.FormatAudioCodec(
                    mediaInfo.PrimaryAudioStream,
                    sceneName) ??
                string.Empty;
            var audioChannels =
                MediaInfoFormatter.FormatAudioChannels(
                    mediaInfo.PrimaryAudioStream);
            var audioChannelsFormatted = audioChannels > 0
                ? audioChannels.ToString("F1", CultureInfo.InvariantCulture)
                : string.Empty;
            var videoBitDepth = mediaInfo.VideoBitDepth > 0
                ? mediaInfo.VideoBitDepth.ToString(CultureInfo.InvariantCulture)
                : "8";
            var audioLanguages =
                mediaInfo.AudioStreams?.Select(stream => stream.Language)
                    .ToList() ??
                [];
            var subtitleLanguages =
                mediaInfo.SubtitleStreams?.Select(stream => stream.Language)
                    .ToList() ??
                [];

            if (TokenNameEquals(tokenName, "MediaInfo Video") ||
                TokenNameEquals(tokenName, "MediaInfo VideoCodec"))
            {
                value = videoCodec;
            }
            else if (TokenNameEquals(tokenName, "MediaInfo VideoBitDepth"))
            {
                value = videoBitDepth;
            }
            else if (TokenNameEquals(tokenName, MediaInfo3DToken))
            {
                value = mediaInfo.VideoMultiViewCount > 1 ? "3D" : string.Empty;
            }
            else if (TokenNameEquals(tokenName, "MediaInfo VideoDynamicRange"))
            {
                value = MediaInfoFormatter.FormatVideoDynamicRange(mediaInfo);
            }
            else if (TokenNameEquals(tokenName, "MediaInfo VideoDynamicRangeType"))
            {
                value = MediaInfoFormatter.FormatVideoDynamicRangeType(mediaInfo);
            }
            else if (TokenNameEquals(tokenName, "MediaInfo Audio") ||
                     TokenNameEquals(tokenName, "MediaInfo AudioCodec"))
            {
                value = audioCodec;
            }
            else if (TokenNameEquals(tokenName, "MediaInfo AudioChannels"))
            {
                value = audioChannelsFormatted;
            }
            else if (TokenNameEquals(tokenName, "MediaInfo AudioLanguages"))
            {
                value = GetLanguagesToken(audioLanguages, filter, true);
            }
            else if (TokenNameEquals(tokenName, "MediaInfo AudioLanguagesAll"))
            {
                value = GetLanguagesToken(audioLanguages, filter, false);
            }
            else if (TokenNameEquals(tokenName, "MediaInfo SubtitleLanguages") ||
                     TokenNameEquals(tokenName, "MediaInfo SubtitleLanguagesAll"))
            {
                value = GetLanguagesToken(subtitleLanguages, filter, false);
            }
            else if (TokenNameEquals(tokenName, "MediaInfo Simple"))
            {
                value = $"{videoCodec} {audioCodec}";
            }
            else
            {
                value =
                    $"{videoCodec} {audioCodec}{GetLanguagesToken(audioLanguages, filter, true)} " +
                    GetLanguagesToken(subtitleLanguages, filter, false);
            }

            return true;
        }

        private static string GetLanguagesToken(
            IReadOnlyCollection<string> mediaInfoLanguages,
            string filter,
            bool skipEnglishOnly)
        {
            var tokens = (mediaInfoLanguages ?? Array.Empty<string>())
                .Where(language =>
                    language.IsNotNullOrWhiteSpace() &&
                    !language.Equals(
                        "und",
                        StringComparison.OrdinalIgnoreCase))
                .Select(NormalizeMediaInfoLanguageCode)
                .Distinct()
                .ToList();

            var filteredTokens = tokens;

            if (filter.IsNotNullOrWhiteSpace())
            {
                if (filter.StartsWith("-"))
                {
                    var excluded = filter.Substring(1)
                        .Split(
                            ['+', ',', '-'],
                            StringSplitOptions.RemoveEmptyEntries)
                        .Select(item => item.ToUpperInvariant())
                        .ToList();

                    filteredTokens = tokens
                        .Where(token => !excluded.Contains(token))
                        .ToList();
                }
                else
                {
                    var included = filter
                        .Split(
                            ['+', ','],
                            StringSplitOptions.RemoveEmptyEntries)
                        .Select(item => item.ToUpperInvariant())
                        .ToList();

                    filteredTokens = included
                        .Where(tokens.Contains)
                        .Distinct()
                        .ToList();
                }

                if (filter.EndsWith("+") &&
                    filteredTokens.Count != tokens.Count)
                {
                    filteredTokens.Add("--");
                }
            }

            if (skipEnglishOnly &&
                filteredTokens.Count == 1 &&
                filteredTokens[0] == "EN")
            {
                return string.Empty;
            }

            return filteredTokens.Count == 0
                ? string.Empty
                : $"[{string.Join("+", filteredTokens)}]";
        }

        private static string NormalizeMediaInfoLanguageCode(string language)
        {
            var trimmed = language.Trim();
            var knownLanguage = IsoLanguages.Find(trimmed);

            if (knownLanguage != null)
            {
                return knownLanguage.TwoLetterCode.ToUpperInvariant();
            }

            if (trimmed.Equals("khk", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("mvf", StringComparison.OrdinalIgnoreCase))
            {
                return "MN";
            }

            try
            {
                return new CultureInfo(trimmed)
                    .TwoLetterISOLanguageName
                    .ToUpperInvariant();
            }
            catch (CultureNotFoundException)
            {
                return trimmed.ToUpperInvariant();
            }
        }

        private static bool TryGetCustomFormatToken(
            string token,
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            out string value)
        {
            const string formatsToken = "Custom Formats";
            const string formatToken = "Custom Format";

            var separatorIndex = token.IndexOf(':');
            var tokenName = separatorIndex >= 0
                ? token.Substring(0, separatorIndex)
                : token;
            var filter = separatorIndex >= 0
                ? token.Substring(separatorIndex + 1)
                : null;

            if (TokenNameEquals(tokenName, formatToken))
            {
                if (filter.IsNullOrWhiteSpace())
                {
                    value = string.Empty;
                    return true;
                }

                value = (customFormats ?? Array.Empty<MovieCustomFormat>())
                    .FirstOrDefault(format =>
                        format.IncludeCustomFormatWhenRenaming &&
                        format.Name.Equals(
                            filter,
                            StringComparison.OrdinalIgnoreCase))
                    ?.Name ?? string.Empty;
                return true;
            }

            if (TokenNameEquals(tokenName, formatsToken))
            {
                if (separatorIndex >= 0 &&
                    (filter.IsNullOrWhiteSpace() || filter == "-"))
                {
                    value = null;
                    return false;
                }

                value = GetCustomFormatsToken(customFormats, filter);
                return true;
            }

            value = null;
            return false;
        }

        private static string GetCustomFormatsToken(
            IReadOnlyCollection<MovieCustomFormat> customFormats,
            string filter)
        {
            var tokens = (customFormats ?? Array.Empty<MovieCustomFormat>())
                .Where(format => format.IncludeCustomFormatWhenRenaming)
                .ToList();
            var filteredTokens = tokens;

            if (filter.IsNotNullOrWhiteSpace())
            {
                if (filter.StartsWith("-"))
                {
                    var splitFilter = filter.Substring(1).Split(',');
                    filteredTokens = tokens
                        .Where(format =>
                            !splitFilter.Contains(
                                format.Name,
                                StringComparer.OrdinalIgnoreCase))
                        .ToList();
                }
                else
                {
                    var splitFilter = filter.Split(',');
                    filteredTokens = tokens
                        .Where(format =>
                            splitFilter.Contains(
                                format.Name,
                                StringComparer.OrdinalIgnoreCase))
                        .ToList();
                }
            }

            return string.Join(" ", filteredTokens.Select(format => format.Name));
        }

        private static string FormatEditionToken(string edition)
        {
            if (edition.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            var value = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(edition.ToLowerInvariant());

            value = Regex.Replace(
                value,
                @"((?:\b|_)\d{1,3}(?:st|th|rd|nd)(?:\b|_))",
                match => match.Groups[1].Value.ToLowerInvariant(),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            value = Regex.Replace(
                value,
                @"((?:\b|_)(?:IMAX|3D|SDR|HDR|DV)(?:\b|_))",
                match => match.Groups[1].Value.ToUpperInvariant(),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            return value;
        }

        private static string CleanNamingTitle(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            title = title.Replace("&", "and");
            title = NamingCleanReplaceCharsRegex.Replace(title, " ");
            title = NamingCleanRemoveCharsRegex.Replace(title, string.Empty);

            return title.RemoveDiacritics();
        }

        private static string CleanNamingTitleThe(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            var match = TitlePrefixRegex.Match(title);
            if (!match.Success)
            {
                return CleanNamingTitle(title);
            }

            return $"{CleanNamingTitle(match.Groups[2].Value).Trim()}, {match.Groups[1].Value}{CleanNamingTitle(match.Groups[3].Value)}";
        }

        private static string TitleThe(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            return TitlePrefixRegex.Replace(title, "$2, $1$3");
        }

        private static string TitleFirstCharacter(string title)
        {
            var titleThe = TitleThe(title);

            foreach (var character in titleThe)
            {
                if (char.IsLetterOrDigit(character))
                {
                    return character.ToString().ToUpperInvariant().RemoveDiacritics()[0].ToString();
                }
            }

            return "_";
        }

        private static string ReplaceReservedDeviceNames(string value)
        {
            return ReservedDeviceNamesRegex.Replace(
                value,
                match => match.Value.Replace(".", "_"));
        }

        private static string RemoveEmptyIdTags(string value, Movie movie)
        {
            if (movie.ImdbId.IsNullOrWhiteSpace())
            {
                value = EmptyImdbTagRegex.Replace(value, string.Empty);
            }

            if (movie.TmdbId <= 0)
            {
                value = EmptyTmdbTagRegex.Replace(value, string.Empty);
            }

            return value;
        }

        private static string CleanComponent(string value, MovieNamingConfig namingConfig)
        {
            var result = value;

            if (namingConfig.ReplaceIllegalCharacters)
            {
                if (namingConfig.ColonReplacementFormat == ColonReplacementFormat.Smart)
                {
                    result = result.Replace(": ", " - ");
                    result = result.Replace(":", "-");
                }
                else
                {
                    var replacement = namingConfig.ColonReplacementFormat switch
                    {
                        ColonReplacementFormat.Dash => "-",
                        ColonReplacementFormat.SpaceDash => " -",
                        ColonReplacementFormat.SpaceDashSpace => " - ",
                        ColonReplacementFormat.Custom => namingConfig.CustomColonReplacementFormat ?? string.Empty,
                        _ => string.Empty
                    };

                    result = result.Replace(":", replacement);
                }
            }
            else
            {
                result = result.Replace(":", string.Empty);
            }

            for (var i = 0; i < BadCharacters.Length; i++)
            {
                result = result.Replace(
                    BadCharacters[i],
                    namingConfig.ReplaceIllegalCharacters ? GoodCharacters[i] : string.Empty);
            }

            return result.TrimStart(' ', '.').TrimEnd(' ');
        }
    }
}
