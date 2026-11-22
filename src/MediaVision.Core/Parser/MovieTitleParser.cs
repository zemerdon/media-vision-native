using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Parser
{
    public static class MovieTitleParser
    {
        private static readonly Logger Logger = MediaVisionLogger.GetLogger(typeof(MovieTitleParser));

        private static readonly Regex HardcodedSubsRegex = new Regex(
            @"\b((?<hcsub>(\w+(?<!SOFT|MULTI|HORRIBLE)SUBS?))|(?<hc>(HC|SUBBED)))\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace);

        private static readonly Regex MovieWithYearRegex = new Regex(
            @"^(?<title>.+?)[ ._\-\(\[]+(?<year>(?:18|19|20)\d{2})[\)\]]?(?=$|[ ._\-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex QualityBoundaryRegex = new Regex(
            @"(?:^|[ ._-])(?:480p|576p|720p|1080[pi]|2160p|web[ ._-]?(?:dl|rip)|bluray|b[dr]rip|hdtv|dvdrip|remux)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ImdbIdRegex = new Regex(
            @"(?<imdbid>tt\d{7,10})",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SeparatorRegex = new Regex(
            @"[._]+",
            RegexOptions.Compiled);

        private static readonly Regex DuplicateSpacesRegex = new Regex(
            @"\s{2,}",
            RegexOptions.Compiled);

        private static readonly Regex EditionRegex = new Regex(
            @"(?:^|[ ._\-(])(?<edition>(?:(?:Director['’]?s|Collector['’]?s|Special|Final|Assembly|Imperial|Diamond|Signature|Hunter|Rogue)(?:[ ._-]+(?:Cut|Edition|Version))|(?:\d{2,3}(?:th)?[ ._-]+Anniversary)(?:[ ._-]+(?:Cut|Edition|Version))?|(?:Extended|Ultimate|Theatrical|Despecialized)(?:[ ._-]+(?:Cut|Edition|Version))?|Uncensored|Remastered|Unrated|Uncut|Open[ ._-]+Matte|IMAX|Fan[ ._-]+Edit|Restored|[234][ ._-]*in[ ._-]*1))(?=$|[ ._\-)])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static ParsedMovieInfo ParseTitle(string title)
        {
            if (title.IsNullOrWhiteSpace() || !title.Any(char.IsLetterOrDigit))
            {
                return null;
            }

            var originalTitle = title;
            var releaseTitle = FileExtensions.RemoveFileExtension(title).Trim('-', '_');

            releaseTitle = ParserCommon.WebsitePrefixRegex.Replace(releaseTitle);
            releaseTitle = ParserCommon.WebsitePostfixRegex.Replace(releaseTitle);
            releaseTitle = ParserCommon.CleanTorrentSuffixRegex.Replace(releaseTitle);

            var match = MovieWithYearRegex.Match(releaseTitle);
            var year = 0;
            string movieTitle;
            string edition;

            if (match.Success)
            {
                movieTitle = match.Groups["title"].Value;
                int.TryParse(match.Groups["year"].Value, out year);

                edition = ExtractEdition(movieTitle, out movieTitle);

                if (edition.IsNullOrWhiteSpace())
                {
                    var suffix = releaseTitle.Substring(match.Index + match.Length);
                    edition = ExtractEdition(suffix, out _);
                }
            }
            else
            {
                var qualityBoundary = QualityBoundaryRegex.Match(releaseTitle);
                movieTitle = qualityBoundary.Success
                    ? releaseTitle.Substring(0, qualityBoundary.Index)
                    : releaseTitle;
                edition = ExtractEdition(movieTitle, out movieTitle);
            }

            movieTitle = NormalizeDisplayTitle(movieTitle);

            if (movieTitle.IsNullOrWhiteSpace())
            {
                return null;
            }

            var imdbMatch = ImdbIdRegex.Match(releaseTitle);
            var imdbId = imdbMatch.Success
                ? Parser.NormalizeImdbId(imdbMatch.Groups["imdbid"].Value)
                : null;

            var result = new ParsedMovieInfo
            {
                MovieTitle = movieTitle,
                OriginalTitle = originalTitle,
                ReleaseTitle = releaseTitle,
                Year = year,
                ImdbId = imdbId,
                Quality = MovieQualityCatalog.FromSeriesParser(QualityParser.ParseQuality(releaseTitle)),
                Languages = LanguageParser.ParseLanguages(releaseTitle),
                ReleaseGroup = ReleaseGroupParser.ParseReleaseGroup(releaseTitle),
                Edition = edition,
                HardcodedSubs = ParseHardcodedSubs(releaseTitle)
            };

            Logger.Debug("Movie parsed. {0}", result);

            return result;
        }

        public static string ParseHardcodedSubs(string title)
        {
            var subMatch = HardcodedSubsRegex.Matches(title)
                .OfType<Match>()
                .LastOrDefault();

            if (subMatch == null || !subMatch.Success)
            {
                return null;
            }

            if (subMatch.Groups["hcsub"].Success)
            {
                return subMatch.Groups["hcsub"].Value;
            }

            if (subMatch.Groups["hc"].Success)
            {
                return "Generic Hardcoded Subs";
            }

            return null;
        }

        public static string CleanMovieTitle(this string title)
        {
            return title.CleanSeriesTitle();
        }

        private static string ExtractEdition(string value, out string cleanedValue)
        {
            cleanedValue = value;

            if (value.IsNullOrWhiteSpace())
            {
                return null;
            }

            var match = EditionRegex.Match(value);
            if (!match.Success)
            {
                return null;
            }

            cleanedValue = value.Remove(match.Index, match.Length);

            var edition = match.Groups["edition"].Value;
            edition = Regex.Replace(edition, @"[._-]+", " ");
            edition = DuplicateSpacesRegex.Replace(edition, " ");

            return edition.Trim();
        }

        private static string NormalizeDisplayTitle(string title)
        {
            title = SeparatorRegex.Replace(title, " ");
            title = DuplicateSpacesRegex.Replace(title, " ");
            return title.Trim(' ', '-', '_');
        }
    }
}
