#pragma warning disable SA1117, SA1515, SA1503, SA1519, SA1500
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Tv;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using SeriesModel = MediaVision.Core.Tv.Series;

namespace MediaVision.Api.V3.Series
{
    public sealed class ImdbTitleReviewRow
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public string FolderName { get; set; }
        public int Year { get; set; }
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public string MetadataSource { get; set; }
    }

    public sealed class ImdbTitleReviewCandidate
    {
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string Confidence { get; set; }
        public string VerificationToken { get; set; }
    }

    public sealed class ImdbTitleReviewOptions
    {
        public List<ImdbTitleReviewCandidate> Candidates { get; set; } = new();
    }

    public sealed class ImdbTitleReviewConfirmRequest
    {
        public int SeriesId { get; set; }
        public string ImdbId { get; set; }
        public string SearchTerm { get; set; }
        public string VerificationToken { get; set; }
        public bool Confirm { get; set; }
        public bool ReplaceExisting { get; set; }
        public bool ConfirmDifferentTitle { get; set; }
    }

    // Series-only identity audit. The physical folder is the independent
    // matching input regardless of metadata source. An existing primary
    // IMDb identity is protected from changes to episodes and files.
    [V3ApiController("series/imdb-title-review")]
    public sealed class SeriesImdbTitleReviewController : Controller
    {
        private readonly ISeriesService _series;
        private readonly ISeriesImdbMetadataLookup _imdb;

        public SeriesImdbTitleReviewController(ISeriesService series, ISeriesImdbMetadataLookup imdb)
        {
            _series = series;
            _imdb = imdb;
        }

        [HttpGet]
        public List<ImdbTitleReviewRow> List()
        {
            return _series.GetAllSeries()
                .Where(s => s.Id > 0)
                .OrderBy(s => SeriesTitleFolderIdentity.FolderName(s))
                .ThenBy(s => s.Id)
                .Select(s => new ImdbTitleReviewRow
                {
                    SeriesId = s.Id,
                    Title = s.Title,
                    FolderName = SeriesTitleFolderIdentity.FolderName(s),
                    Year = s.Year,
                    TvdbId = s.TvdbId,
                    ImdbId = s.ImdbId,
                    MetadataSource = s.MetadataSource.ToString().ToLowerInvariant()
                }).ToList();
        }

        [HttpGet("candidates")]
        public ImdbTitleReviewOptions Candidates(
            [FromQuery] int seriesId, [FromQuery] string searchTerm = null)
        {
            var series = RequireSeries(seriesId);
            var folder = SeriesTitleFolderIdentity.Parse(series);
            var term = (searchTerm ?? folder.Term)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
                throw new BadRequestException("Enter a short Series folder title to search IMDb.");

            var candidates = (_imdb.SearchTitles(term,
                folder.Year > 0 ? folder.Year : null,
                new[] { "tvSeries", "tvMiniSeries" }, 30) ?? new List<ImdbTitleEntry>())
                .Where(candidate => candidate != null &&
                    (candidate.TitleType == "tvSeries" || candidate.TitleType == "tvMiniSeries") &&
                    candidate.Tconst > 0)
                .GroupBy(candidate => candidate.Tconst)
                .Where(group => group.All(item =>
                    item.StartYear == group.First().StartYear &&
                    string.Equals(item.PrimaryTitle, group.First().PrimaryTitle,
                        StringComparison.OrdinalIgnoreCase)))
                .Select(group => group.First())
                .Select(candidate =>
                {
                    var id = ImdbTsvReader.FormatTconst(candidate.Tconst);
                    var title = !string.IsNullOrWhiteSpace(candidate.PrimaryTitle) ?
                        candidate.PrimaryTitle : candidate.OriginalTitle;
                    if (string.IsNullOrWhiteSpace(title))
                        return null;

                    var perfect = SeriesTitleFolderIdentity.TitleAgrees(series, title) &&
                        folder.Year > 0 && candidate.StartYear == folder.Year;
                    return new ImdbTitleReviewCandidate
                    {
                        ImdbId = id,
                        Title = title,
                        Year = candidate.StartYear,
                        Confidence = perfect ? "perfect" : "suggested",
                        VerificationToken = MakeToken(series, term, id, title,
                            candidate.StartYear, candidate.TitleType)
                    };
                })
                .Where(candidate => candidate != null)
                .Take(30).ToList();

            return new ImdbTitleReviewOptions { Candidates = candidates };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] ImdbTitleReviewConfirmRequest request)
        {
            if (request == null || request.SeriesId <= 0 || !request.Confirm ||
                string.IsNullOrWhiteSpace(request.VerificationToken) ||
                string.IsNullOrWhiteSpace(request.ImdbId))
                throw new BadRequestException("Explicitly confirm the IMDb folder match.");

            var options = Candidates(request.SeriesId, request.SearchTerm);
            var candidate = options.Candidates.SingleOrDefault(c =>
                c.ImdbId == request.ImdbId &&
                string.Equals(c.VerificationToken, request.VerificationToken,
                    StringComparison.Ordinal));
            if (candidate == null)
                throw new BadRequestException("IMDb title evidence changed. Search and confirm again.");

            var series = RequireSeries(request.SeriesId);
            var title = _imdb.GetSeries(candidate.ImdbId);
            var liveName = !string.IsNullOrWhiteSpace(title?.PrimaryTitle) ?
                title.PrimaryTitle : title?.OriginalTitle;
            if (title == null ||
                (title.TitleType != "tvSeries" && title.TitleType != "tvMiniSeries") ||
                !string.Equals(liveName, candidate.Title, StringComparison.Ordinal) ||
                title.StartYear != candidate.Year ||
                SeriesTitleFolderIdentity.YearContradicts(series, title.StartYear))
                throw new BadRequestException("IMDb title evidence changed or conflicts with the folder year.");

            if (!SeriesTitleFolderIdentity.TitleAgrees(series, candidate.Title) &&
                !request.ConfirmDifferentTitle)
                throw new BadRequestException("Confirm the IMDb title differs from the physical Series folder.");

            var alreadyOwned = _series.FindByImdbId(candidate.ImdbId);
            if (alreadyOwned != null && alreadyOwned.Id != series.Id)
                throw new BadRequestException("That IMDb ID belongs to another Series.");

            if (string.Equals(series.ImdbId, candidate.ImdbId, StringComparison.OrdinalIgnoreCase))
                return new { seriesId = series.Id, imdbId = series.ImdbId,
                    metadataSource = series.MetadataSource.ToString().ToLowerInvariant(),
                    status = "verified_no_change" };

            if (!string.IsNullOrWhiteSpace(series.ImdbId))
            {
                if (series.MetadataSource == SeriesMetadataSource.Imdb)
                    throw new BadRequestException(
                        "IMDb is the primary Series identity. Use the protected Fix Match workflow to change it.");
                if (!request.ReplaceExisting)
                    throw new BadRequestException("Replacing an existing IMDb ID requires separate explicit confirmation.");
            }

            series.ImdbId = candidate.ImdbId;
            _series.UpdateSeries(series, false, false);
            return new { seriesId = series.Id, imdbId = series.ImdbId,
                metadataSource = series.MetadataSource.ToString().ToLowerInvariant(),
                status = "linked" };
        }

        private SeriesModel RequireSeries(int id)
        {
            var series = id > 0 ? _series.GetSeries(id) : null;
            if (series == null)
                throw new BadRequestException("The existing Series must be selected before matching.");
            return series;
        }

        private static string MakeToken(SeriesModel series, string term,
            string candidateId, string candidateName, int candidateYear, string candidateType)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                series.Id, series.Path, series.TvdbId, series.ImdbId,
                series.MetadataSource, series.Title, series.Year,
                Folder = SeriesTitleFolderIdentity.FolderName(series),
                SearchTerm = term,
                CandidateId = candidateId, CandidateName = candidateName,
                CandidateYear = candidateYear, CandidateType = candidateType
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
