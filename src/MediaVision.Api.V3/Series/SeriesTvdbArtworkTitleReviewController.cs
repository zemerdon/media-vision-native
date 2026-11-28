#pragma warning disable SA1117, SA1515, SA1500, SA1503, SA1519, SA1500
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
    public sealed class TvdbArtworkTitleReviewRow
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public string FolderName { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
        public int TvdbId { get; set; }
        public string MetadataSource { get; set; }
    }

    public sealed class TvdbArtworkTitleReviewCandidate
    {
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string Confidence { get; set; }
        public string VerificationToken { get; set; }
    }

    public sealed class TvdbArtworkTitleReviewOptions
    {
        public List<TvdbArtworkTitleReviewCandidate> Candidates { get; set; } = new();
    }

    public sealed class TvdbArtworkTitleReviewConfirmRequest
    {
        public int SeriesId { get; set; }
        public int TvdbId { get; set; }
        public string SearchTerm { get; set; }
        public string VerificationToken { get; set; }
        public bool Confirm { get; set; }
        public bool ReplaceExisting { get; set; }
        public bool ConfirmDifferentTitle { get; set; }
    }

    // Audit EVERY existing Series folder against TVDb, irrespective of
    // configured primary metadata provider. This is not Library Import,
    // provider conversion, or a way to remap a primary TVDb episode identity.
    [V3ApiController("series/tvdb-artwork-title-review")]
    public sealed class SeriesTvdbArtworkTitleReviewController : Controller
    {
        private readonly ISeriesService _series;
        private readonly ITvdbSeriesSearch _tvdb;
        private readonly ISeriesImdbMetadataLookup _imdb;

        public SeriesTvdbArtworkTitleReviewController(
            ISeriesService series, ITvdbSeriesSearch tvdb, ISeriesImdbMetadataLookup imdb)
        {
            _series = series;
            _tvdb = tvdb;
            _imdb = imdb;
        }

        [HttpGet]
        public List<TvdbArtworkTitleReviewRow> List()
        {
            return _series.GetAllSeries()
                .Where(s => s.Id > 0)
                .OrderBy(s => SeriesTitleFolderIdentity.FolderName(s))
                .ThenBy(s => s.Id)
                .Select(s => new TvdbArtworkTitleReviewRow
                {
                    SeriesId = s.Id,
                    Title = s.Title,
                    FolderName = SeriesTitleFolderIdentity.FolderName(s),
                    Year = s.Year,
                    ImdbId = s.ImdbId,
                    TvdbId = s.TvdbId,
                    MetadataSource = s.MetadataSource.ToString().ToLowerInvariant()
                }).ToList();
        }

        [HttpGet("candidates")]
        public TvdbArtworkTitleReviewOptions Candidates(
            [FromQuery] int seriesId, [FromQuery] string searchTerm = null)
        {
            var series = RequireSeries(seriesId);
            var term = (searchTerm ?? SeriesTitleFolderIdentity.Parse(series).Term)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
                throw new BadRequestException("Enter a short Series folder title to search TVDb.");

            var raw = _tvdb.SearchForNewSeries(term) ?? new List<SeriesModel>();
            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId);

            // This independent evidence helps distinguish a verified
            // IMDb->TVDb identity from a merely exact folder-name suggestion.
            // Never require IMDb when a TVDb-only Series has no IMDb ID.
            if (imdbId != null)
            {
                try
                {
                    raw.AddRange(_tvdb.SearchForNewSeriesByImdbId(imdbId) ??
                        new List<SeriesModel>());
                }
                catch
                {
                    // Optional verification is unavailable; no invented
                    // certainty. The ordinary TVDb folder search still works.
                }
            }

            var verifiedImdb = false;
            if (imdbId != null)
            {
                try
                {
                    var title = _imdb.GetSeries(imdbId);
                    verifiedImdb = title != null &&
                        title.TitleType is "tvSeries" or "tvMiniSeries" &&
                        (title.StartYear <= 0 ||
                            SeriesTitleFolderIdentity.Parse(series).Year <= 0 ||
                            title.StartYear == SeriesTitleFolderIdentity.Parse(series).Year);
                }
                catch
                {
                    // An offline IMDb service never prevents TVDb matching.
                }
            }

            return new TvdbArtworkTitleReviewOptions
            {
                Candidates = raw.Where(candidate =>
                        candidate != null && candidate.TvdbId > 0 &&
                        !string.IsNullOrWhiteSpace(candidate.Title))
                    .GroupBy(candidate => candidate.TvdbId)
                    // Two contradictory provider records for the same TVDb
                    // identity must not turn into a claimed verified result.
                    .Where(group => group.All(item =>
                        item.Year == group.First().Year &&
                        string.Equals(item.Title, group.First().Title,
                            StringComparison.OrdinalIgnoreCase)) &&
                        group.Where(item => !string.IsNullOrWhiteSpace(item.ImdbId))
                            .Select(item => MediaVision.Core.Parser.Parser.NormalizeImdbId(item.ImdbId))
                            .Distinct().Count() <= 1)
                    .Select(group => group.FirstOrDefault(item =>
                        !string.IsNullOrWhiteSpace(item.ImdbId)) ?? group.First())
                    .Take(60)
                    .Select(candidate =>
                    {
                        var folderAgrees = SeriesTitleFolderIdentity.TitleAgrees(series, candidate.Title);
                        var folderYear = SeriesTitleFolderIdentity.Parse(series).Year;
                        var crossVerified = verifiedImdb && imdbId != null &&
                            folderAgrees &&
                            (folderYear <= 0 || candidate.Year == folderYear) &&
                            MediaVision.Core.Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId;
                        var perfect = folderAgrees &&
                            folderYear > 0 && candidate.Year == folderYear;
                        return new TvdbArtworkTitleReviewCandidate
                        {
                            TvdbId = candidate.TvdbId,
                            ImdbId = candidate.ImdbId,
                            Title = candidate.Title,
                            Year = candidate.Year,
                            Confidence = crossVerified ? "verified" :
                                perfect ? "perfect" : "suggested",
                            VerificationToken = MakeToken(series, term, candidate)
                        };
                    }).ToList()
            };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] TvdbArtworkTitleReviewConfirmRequest request)
        {
            if (request == null || request.SeriesId <= 0 || request.TvdbId <= 0 ||
                !request.Confirm || string.IsNullOrWhiteSpace(request.VerificationToken))
                throw new BadRequestException("Explicitly confirm the TVDb folder match.");

            var options = Candidates(request.SeriesId, request.SearchTerm);
            var candidate = options.Candidates.SingleOrDefault(item =>
                item.TvdbId == request.TvdbId &&
                string.Equals(item.VerificationToken, request.VerificationToken,
                    StringComparison.Ordinal));
            if (candidate == null)
                throw new BadRequestException("TVDb identity evidence changed. Search and confirm again.");

            var series = RequireSeries(request.SeriesId);
            if (SeriesTitleFolderIdentity.YearContradicts(series, candidate.Year))
                throw new BadRequestException("TVDb title year contradicts the physical folder year.");

            if (!string.IsNullOrWhiteSpace(series.ImdbId) &&
                !string.IsNullOrWhiteSpace(candidate.ImdbId) &&
                MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId) !=
                MediaVision.Core.Parser.Parser.NormalizeImdbId(candidate.ImdbId))
                throw new BadRequestException("TVDb candidate contradicts the existing IMDb identity.");

            if (candidate.Confidence == "suggested" &&
                !SeriesTitleFolderIdentity.TitleAgrees(series, candidate.Title) &&
                !request.ConfirmDifferentTitle)
                throw new BadRequestException("Confirm the TVDb title differs from the physical Series folder.");

            if (_series.GetAllSeries().Any(other =>
                other.Id != series.Id && other.TvdbId == request.TvdbId))
                throw new BadRequestException("That TVDb ID already belongs to another Series.");

            if (series.TvdbId == request.TvdbId)
                return new { seriesId = series.Id, tvdbId = series.TvdbId,
                    metadataSource = series.MetadataSource.ToString().ToLowerInvariant(),
                    status = "verified_no_change" };

            if (series.TvdbId > 0)
            {
                if (series.MetadataSource == SeriesMetadataSource.Tvdb)
                    throw new BadRequestException(
                        "TVDb is the primary Series identity. Use the protected Fix Match workflow to change it.");
                if (!request.ReplaceExisting)
                    throw new BadRequestException("Replacing an existing TVDb ID requires separate explicit confirmation.");
            }

            // Auxiliary matching cannot change metadata ownership, episodes,
            // media, files, profiles, monitoring or physical folder paths.
            series.TvdbId = request.TvdbId;
            _series.UpdateSeries(series, false, false);
            return new { seriesId = series.Id, tvdbId = series.TvdbId,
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

        private static string MakeToken(SeriesModel series, string term, SeriesModel candidate)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                series.Id, series.Path, series.Title, series.Year,
                series.ImdbId, series.TvdbId, series.MetadataSource,
                SearchTerm = term, Folder = SeriesTitleFolderIdentity.FolderName(series),
                CandidateId = candidate.TvdbId, CandidateTitle = candidate.Title,
                CandidateYear = candidate.Year, CandidateImdbId = candidate.ImdbId
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
