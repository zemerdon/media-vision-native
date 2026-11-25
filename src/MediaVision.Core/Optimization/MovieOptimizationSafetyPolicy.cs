using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.Movies;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Optimization;

// Independent identity and completed-file safety checks. Unverifiable
// optimized replacements must never displace a registered feature film.
public static class MovieOptimizationSafetyPolicy
{
    private static readonly Regex CompanionTitle = new(
        @"(?:^|[^\p{L}\p{Nd}])(?:extras|featurettes?|trailers?|samples?|deleted[._ -]?scenes|behind[._ -]?the[._ -]?scenes|subpack)(?=$|[^\p{L}\p{Nd}])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ArchivePart = new(
        @"(?:\.rar(?:$|[._ -])|\bpart[._ -]?0{0,2}1\b.*\brar\b|\bpart0{2,}1\b)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TitleTokens = new(@"[^\p{L}\p{Nd}]+", RegexOptions.Compiled);

    private static readonly Regex HevcLabel = new(@"(?:^|[^a-z0-9])(?:x265|h265|hevc)(?:$|[^a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AvcLabel = new(@"(?:^|[^a-z0-9])(?:x264|h264|avc)(?:$|[^a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Av1Label = new(@"(?:^|[^a-z0-9])av1(?:$|[^a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool IsCompanionOrArchive(string title) =>
        !string.IsNullOrWhiteSpace(title) &&
        (CompanionTitle.IsMatch(title) || ArchivePart.IsMatch(title));

    public static string GetReleaseIssue(Movie movie, string releaseTitle, ParsedMovieInfo parsed)
    {
        if (movie == null || string.IsNullOrWhiteSpace(releaseTitle))
        {
            return "Optimize requires a release title and an identified Movie";
        }

        if (IsCompanionOrArchive(releaseTitle))
        {
            return "Movie release describes extras, a sample, a trailer or an archive part";
        }

        // An indexer can attach the requested IMDb ID to the WRONG title.
        // Verify the release title independently, not just its mapped Movie ID.
        var releaseParsed = MovieTitleParser.ParseTitle(releaseTitle);
        if (releaseParsed == null || releaseParsed.Year <= 0 ||
            movie.Year <= 0 || releaseParsed.Year != movie.Year)
        {
            return "Optimize cannot independently establish the release Movie year";
        }

        if (!IsRecognizedTitle(movie, releaseParsed.MovieTitle))
        {
            return "Release title does not independently match the requested Movie";
        }

        if (parsed?.Year > 0 && parsed.Year != movie.Year)
        {
            return "Parsed release year conflicts with the requested Movie";
        }

        return null;
    }

    private static bool IsRecognizedTitle(Movie movie, string title)
    {
        var clean = Normalize(title);
        if (clean.Length == 0)
        {
            return false;
        }

        var names = new[] { movie.Title, movie.OriginalTitle }
            .Concat(movie.AlternateTitles?.Select(x => x.Title) ?? Enumerable.Empty<string>());
        return names.Any(name => clean == Normalize(name));
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().Replace("&", " and ").ToLowerInvariant();
        return TitleTokens.Replace(normalized, " ").Trim();
    }

    public static string GetActualFileIssue(
        Movie movie,
        QualityModel quality,
        MediaInfoModel info,
        string releaseTitle,
        string sourceFile)
    {
        if (info == null || info.Width <= 0 || info.Height <= 0 ||
            info.RunTime <= TimeSpan.Zero || info.AudioStreams?.Count is not > 0)
        {
            return "Optimize cannot verify completed Movie video, runtime and audio metadata";
        }

        var resolution = quality?.Quality?.Resolution ?? 0;
        if (resolution <= 0)
        {
            return "Optimize cannot verify the expected Movie quality resolution";
        }

        if (!OptimizationVideoResolution.Matches(
            resolution, info.Width, info.Height))
        {
            return $"Completed Movie resolution {info.Width}x{info.Height} is below claimed {resolution}p";
        }

        if (movie?.Runtime is not > 0 ||
            info.RunTime.TotalMinutes < movie.Runtime * 0.90 ||
            info.RunTime.TotalMinutes > movie.Runtime * 1.25)
        {
            return $"Completed Movie runtime {info.RunTime} does not match the expected feature length";
        }

        var codec = (info.VideoFormat ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(codec))
        {
            return "Optimize cannot verify the completed Movie video codec";
        }

        if ((HevcLabel.IsMatch(releaseTitle ?? string.Empty) &&
             codec is not ("hevc" or "h265" or "hev1")) ||
            (AvcLabel.IsMatch(releaseTitle ?? string.Empty) &&
             codec is not ("h264" or "avc" or "avc1")) ||
            (Av1Label.IsMatch(releaseTitle ?? string.Empty) && codec != "av1"))
        {
            return $"Completed Movie codec {codec} conflicts with advertised release codec";
        }

        if (IsCompanionOrArchive(Path.GetFileName(sourceFile)) ||
            IsCompanionOrArchive(Path.GetFileName(Path.GetDirectoryName(sourceFile))))
        {
            return "Completed Movie path contains a companion-extra or archive-part marker";
        }

        return null;
    }
}
