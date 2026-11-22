#pragma warning disable SA1117, SA1515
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
        public int Year { get; set; }
        public int TvdbId { get; set; }
    }

    public sealed class ImdbTitleReviewCandidate
    {
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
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
    }

    // A separate, optional Series-only secondary title matcher. It cannot
    // convert providers, change an existing trusted ID, remap episodes or files.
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
                .Where(s => s.Id > 0 && s.MetadataSource == SeriesMetadataSource.Tvdb &&
                            s.TvdbId > 0 && string.IsNullOrWhiteSpace(s.ImdbId))
                .OrderBy(s => s.Title).ThenBy(s => s.Id)
                .Select(s => new ImdbTitleReviewRow
                {
                    SeriesId = s.Id, Title = s.Title, Year = s.Year, TvdbId = s.TvdbId
                }).ToList();
        }

        [HttpGet("candidates")]
        public ImdbTitleReviewOptions Candidates([FromQuery] int seriesId, [FromQuery] string searchTerm = null)
        {
            var series = RequireUnmatchedTvdbSeries(seriesId);
            var term = (searchTerm ?? series.Title)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
            {
                throw new BadRequestException("Enter a short Series title to search IMDb.");
            }

            var candidates = (_imdb.SearchTitles(term, series.Year > 0 ? series.Year : null,
                new[] { "tvSeries", "tvMiniSeries" }, 30) ?? new List<ImdbTitleEntry>())
                .Where(candidate => candidate != null &&
                    (candidate.TitleType == "tvSeries" || candidate.TitleType == "tvMiniSeries") &&
                    candidate.Tconst > 0 &&
                    (series.Year <= 0 || candidate.StartYear == series.Year))
                .GroupBy(candidate => candidate.Tconst)
                .Select(group => group.First())
                .Select(candidate =>
                {
                    var id = ImdbTsvReader.FormatTconst(candidate.Tconst);
                    var title = !string.IsNullOrWhiteSpace(candidate.PrimaryTitle) ?
                        candidate.PrimaryTitle : candidate.OriginalTitle;
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        return null;
                    }

                    return new ImdbTitleReviewCandidate
                    {
                        ImdbId = id,
                        Title = title,
                        Year = candidate.StartYear,
                        VerificationToken = MakeToken(series, term, id, title,
                            candidate.StartYear, candidate.TitleType)
                    };
                })
                .Where(candidate => candidate != null)
                .OrderBy(candidate => candidate.Title)
                .ThenBy(candidate => candidate.ImdbId)
                .ToList();

            return new ImdbTitleReviewOptions { Candidates = candidates };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] ImdbTitleReviewConfirmRequest request)
        {
            if (request == null || request.SeriesId <= 0 || !request.Confirm ||
                string.IsNullOrWhiteSpace(request.VerificationToken) ||
                string.IsNullOrWhiteSpace(request.ImdbId))
            {
                throw new BadRequestException("Explicitly confirm a verified IMDb title.");
            }

            // Re-query the current evidence and local Series identity before
            // writing. A stale UI token is never sufficient by itself.
            var options = Candidates(request.SeriesId, request.SearchTerm);
            var candidate = options.Candidates.SingleOrDefault(c =>
                c.ImdbId == request.ImdbId &&
                string.Equals(c.VerificationToken, request.VerificationToken, StringComparison.Ordinal));
            if (candidate == null)
            {
                throw new BadRequestException("IMDb title evidence changed. Search and confirm again.");
            }

            var series = RequireUnmatchedTvdbSeries(request.SeriesId);
            var title = _imdb.GetSeries(candidate.ImdbId);
            var liveName = !string.IsNullOrWhiteSpace(title?.PrimaryTitle) ?
                title.PrimaryTitle : title?.OriginalTitle;
            if (title == null ||
                (title.TitleType != "tvSeries" && title.TitleType != "tvMiniSeries") ||
                !string.Equals(liveName, candidate.Title, StringComparison.Ordinal) ||
                title.StartYear != candidate.Year ||
                (series.Year > 0 && series.Year != title.StartYear))
            {
                throw new BadRequestException("IMDb candidate no longer matches verified Series evidence.");
            }

            var alreadyOwned = _series.FindByImdbId(candidate.ImdbId);
            if (alreadyOwned != null && alreadyOwned.Id != series.Id)
            {
                throw new BadRequestException("That IMDb identity is already assigned to another Series.");
            }

            series.ImdbId = candidate.ImdbId;
            _series.UpdateSeries(series, false, false);
            return new { seriesId = series.Id, imdbId = series.ImdbId, status = "matched" };
        }

        private SeriesModel RequireUnmatchedTvdbSeries(int id)
        {
            var series = id > 0 ? _series.GetSeries(id) : null;
            if (series == null || series.MetadataSource != SeriesMetadataSource.Tvdb ||
                series.TvdbId <= 0 || !string.IsNullOrWhiteSpace(series.ImdbId))
            {
                throw new BadRequestException(
                    "Only TVDb-owned Series without an existing IMDb identity can be matched here.");
            }

            return series;
        }

        private static string MakeToken(SeriesModel series, string term,
            string candidateId, string candidateName, int candidateYear, string candidateType)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                series.Id, series.TvdbId, series.ImdbId, series.MetadataSource,
                series.Title, series.Year, SearchTerm = term,
                CandidateId = candidateId, CandidateName = candidateName,
                CandidateYear = candidateYear, CandidateType = candidateType
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
