#pragma warning disable SA1117, SA1515, SA1500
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
        public int Year { get; set; }
        public string ImdbId { get; set; }
    }

    public sealed class TvdbArtworkTitleReviewCandidate
    {
        public int TvdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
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
    }

    // Series-only auxiliary artwork identity matching, not a metadata
    // ownership conversion. TheTVDB may be disabled as a Series metadata
    // provider while explicitly selected as a separate artwork source.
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
                .Where(s => s.Id > 0 && s.MetadataSource == SeriesMetadataSource.Imdb &&
                            s.TvdbId <= 0 && !string.IsNullOrWhiteSpace(s.ImdbId))
                .OrderBy(s => s.Title).ThenBy(s => s.Id)
                .Select(s => new TvdbArtworkTitleReviewRow
                {
                    SeriesId = s.Id, Title = s.Title, Year = s.Year, ImdbId = s.ImdbId
                }).ToList();
        }

        [HttpGet("candidates")]
        public TvdbArtworkTitleReviewOptions Candidates(
            [FromQuery] int seriesId, [FromQuery] string searchTerm = null)
        {
            var series = RequireUnlinkedImdbSeries(seriesId);
            var term = (searchTerm ?? series.Title)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120)
            {
                throw new BadRequestException("Enter a short Series title to search TVDb.");
            }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId);
            var imdb = _imdb.GetSeries(imdbId);
            if (imdb == null || imdb.TitleType is not ("tvSeries" or "tvMiniSeries") ||
                (imdb.StartYear > 0 && series.Year > 0 && imdb.StartYear != series.Year))
            {
                throw new BadRequestException("Series IMDb identity and release year must be independently verified.");
            }

            var raw = _tvdb.SearchForNewSeriesByImdbId(imdbId) ??
                new List<SeriesModel>();
            var verified = FilterCandidates(raw, series, imdbId, imdb.StartYear);

            // If the provider's IMDb index is incomplete, a bounded title
            // search is allowed, but only an EXACT matching IMDb identity
            // can be returned. A merely similar title is never enough.
            if (verified.Count == 0)
            {
                raw = _tvdb.SearchForNewSeries(term) ?? new List<SeriesModel>();
                verified = FilterCandidates(raw, series, imdbId, imdb.StartYear);
            }

            return new TvdbArtworkTitleReviewOptions
            {
                Candidates = verified.OrderBy(candidate => candidate.Title)
                    .ThenBy(candidate => candidate.TvdbId)
                    .Select(candidate => new TvdbArtworkTitleReviewCandidate
                    {
                        TvdbId = candidate.TvdbId,
                        Title = candidate.Title,
                        Year = candidate.Year,
                        VerificationToken = MakeToken(series, term, candidate)
                    }).ToList()
            };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] TvdbArtworkTitleReviewConfirmRequest request)
        {
            if (request == null || request.SeriesId <= 0 || request.TvdbId <= 0 ||
                !request.Confirm || string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                throw new BadRequestException("Explicitly confirm a verified TVDb artwork identity.");
            }

            // Re-query provider evidence, Series identity and the submitted
            // search term. Reject stale candidates and changed ownership.
            var options = Candidates(request.SeriesId, request.SearchTerm);
            if (!options.Candidates.Any(candidate =>
                candidate.TvdbId == request.TvdbId &&
                string.Equals(candidate.VerificationToken, request.VerificationToken,
                    StringComparison.Ordinal)))
            {
                throw new BadRequestException("TVDb artwork identity changed. Search and confirm again.");
            }

            var series = RequireUnlinkedImdbSeries(request.SeriesId);
            if (_series.GetAllSeries().Any(other =>
                other.Id != series.Id && other.TvdbId == request.TvdbId))
            {
                throw new BadRequestException("That TVDb ID already belongs to another Series.");
            }

            // Only the auxiliary ID is populated. The independently managed
            // IMDb episode inventory, primary provider, files, monitoring
            // and quality profile are never converted or remapped.
            series.TvdbId = request.TvdbId;
            _series.UpdateSeries(series, false, false);

            return new { seriesId = series.Id, tvdbId = series.TvdbId,
                metadataSource = "imdb", status = "linked" };
        }

        private static List<SeriesModel> FilterCandidates(
            IEnumerable<SeriesModel> raw, SeriesModel series, string imdbId, int imdbYear)
        {
            return raw
                .Where(candidate => candidate != null && candidate.TvdbId > 0 &&
                    !string.IsNullOrWhiteSpace(candidate.Title) &&
                    MediaVision.Core.Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId &&
                    (series.Year <= 0 || candidate.Year == series.Year) &&
                    (imdbYear <= 0 || candidate.Year == imdbYear))
                .GroupBy(candidate => candidate.TvdbId)
                // Inconsistent data for one canonical ID must not produce
                // a supposedly verified candidate.
                .Where(group => group.All(item =>
                    item.Year == group.First().Year &&
                    string.Equals(item.Title, group.First().Title,
                        StringComparison.OrdinalIgnoreCase)))
                .Select(group => group.First())
                .Take(60).ToList();
        }

        private SeriesModel RequireUnlinkedImdbSeries(int id)
        {
            var series = id > 0 ? _series.GetSeries(id) : null;
            if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb ||
                series.TvdbId > 0 ||
                MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId) == null)
            {
                throw new BadRequestException(
                    "Only IMDb-primary Series with a valid IMDb identity and no TVDb artwork link can be matched.");
            }

            return series;
        }

        private static string MakeToken(SeriesModel series, string term, SeriesModel candidate)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
            {
                series.Id, series.Title, series.Year, series.ImdbId, series.TvdbId,
                series.MetadataSource, SearchTerm = term,
                CandidateId = candidate.TvdbId, CandidateTitle = candidate.Title,
                CandidateYear = candidate.Year, CandidateImdbId = candidate.ImdbId
            }));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
