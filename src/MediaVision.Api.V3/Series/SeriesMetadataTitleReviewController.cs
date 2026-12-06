#pragma warning disable SA1117, SA1209, SA1515, SA1500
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
using SeriesModel = MediaVision.Core.Tv.Series;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace MediaVision.Api.V3.Series
{
    public sealed class MetadataTitleReviewScanRequest
    {
        public List<int> SeriesIds { get; set; }
    }

    public sealed class MetadataTitleReviewConfirmRequest
    {
        public int SeriesId { get; set; }
        public int TvdbId { get; set; }
        public string SearchTerm { get; set; }
        public string VerificationToken { get; set; }
        public bool Confirm { get; set; }
    }

    public sealed class MetadataTitleReviewCandidate
    {
        public int TvdbId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
        public string VerificationToken { get; set; }
        public bool CanApply => !string.IsNullOrWhiteSpace(VerificationToken);
    }

    public sealed class MetadataTitleReviewOptions
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public string ImdbId { get; set; }
        public string ImdbTitle { get; set; }
        public int ImdbYear { get; set; }
        public string Reason { get; set; }
        public List<MetadataTitleReviewCandidate> Candidates { get; set; } = new();
    }

    [V3ApiController("series/metadata-title-review")]
    public sealed class SeriesMetadataTitleReviewController : Controller
    {
        private const int MaxScanBatch = 20;
        private readonly ISeriesService _series;
        private readonly ITvdbSeriesSearch _tvdb;
        private readonly ISeriesImdbMetadataLookup _imdb;
        private readonly ISeriesMetadataTitleReviewStore _store;
        private readonly ISeriesMetadataOwnershipConversionService _conversion;

        public SeriesMetadataTitleReviewController(
            ISeriesService series,
            ITvdbSeriesSearch tvdb,
            ISeriesImdbMetadataLookup imdb,
            ISeriesMetadataTitleReviewStore store,
            ISeriesMetadataOwnershipConversionService conversion)
        {
            _series = series;
            _tvdb = tvdb;
            _imdb = imdb;
            _store = store;
            _conversion = conversion;
        }

        [HttpGet]
        public List<SeriesMetadataTitleReviewRow> List()
        {
            return _store.List(SeriesMetadataSource.Tvdb);
        }

        // Allows reconstructing a pre-v284 bulk failure list: run a bounded
        // scan of the still-IMDb-owned Series rather than reading old UI state.
        // Read-only: the list itself never scans providers or modifies the DB.
        [HttpGet("scan-targets")]
        public List<int> ScanTargets()
        {
            return _series.GetAllSeries()
                .Where(s => s.MetadataSource == SeriesMetadataSource.Imdb &&
                            s.Id > 0)
                .OrderBy(s => s.Id).Select(s => s.Id).ToList();
        }

        [HttpPost("scan")]
        public object Scan([FromBody] MetadataTitleReviewScanRequest request)
        {
            if (request?.SeriesIds == null ||
                request.SeriesIds.Count is < 1 or > MaxScanBatch ||
                request.SeriesIds.Any(id => id <= 0) ||
                request.SeriesIds.Distinct().Count() != request.SeriesIds.Count)
            {
                throw new BadRequestException("Choose 1 to 20 distinct Series IDs for review scanning.");
            }

            var blocked = 0;
            var ready = 0;
            foreach (var id in request.SeriesIds)
            {
                try
                {
                    var series = _series.GetSeries(id);
                    if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb)
                    {
                        _store.Resolve(id, SeriesMetadataSource.Tvdb);
                        continue;
                    }

                    var preview = _conversion.Preview(id, SeriesMetadataSource.Tvdb);
                    if (preview.CanConvert)
                    {
                        _store.Resolve(id, SeriesMetadataSource.Tvdb);
                        ready++;
                    }
                    else
                    {
                        _store.Record(id, SeriesMetadataSource.Tvdb, "blocked",
                            string.Join("; ", preview.Blockers));
                        blocked++;
                    }
                }
                catch (Exception)
                {
                    _store.Record(id, SeriesMetadataSource.Tvdb, "uncertain",
                        "Provider scan failed. Retry this Series after the provider is reachable.");
                    blocked++;
                }
            }

            return new { scanned = request.SeriesIds.Count, blocked, ready };
        }

        [HttpGet("candidates")]
        public MetadataTitleReviewOptions Candidates(
            [FromQuery] int seriesId, [FromQuery] string searchTerm = null)
        {
            if (seriesId <= 0 || (searchTerm?.Length ?? 0) > 120)
            {
                throw new BadRequestException("Choose a valid Series and a short search title.");
            }

            var series = _series.GetSeries(seriesId);
            if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                throw new BadRequestException("Only IMDb-owned Series can be reconciled to TVDb.");
            }

            var imdbId = MediaVision.Core.Parser.Parser.NormalizeImdbId(series.ImdbId?.Trim().ToLowerInvariant());
            if (string.IsNullOrWhiteSpace(imdbId))
            {
                return new MetadataTitleReviewOptions
                {
                    SeriesId = seriesId,
                    Title = series.Title,
                    Reason = "No verified IMDb identity. Fix the IMDb Series identity first."
                };
            }

            var imdb = _imdb.GetSeries(imdbId);
            var imdbTitle = !string.IsNullOrWhiteSpace(imdb?.PrimaryTitle) ?
                imdb.PrimaryTitle : imdb?.OriginalTitle;
            if (imdb == null || (imdb.TitleType != "tvSeries" &&
                imdb.TitleType != "tvMiniSeries") || string.IsNullOrWhiteSpace(imdbTitle))
            {
                return new MetadataTitleReviewOptions
                {
                    SeriesId = seriesId,
                    Title = series.Title,
                    ImdbId = imdbId,
                    Reason = "IMDb Series identity is unavailable or unsupported."
                };
            }

            var candidates = new List<SeriesModel>();
            candidates.AddRange(_tvdb.SearchForNewSeriesByImdbId(imdbId) ??
                new List<SeriesModel>());
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                candidates.AddRange(_tvdb.SearchForNewSeries(searchTerm.Trim()) ??
                    new List<SeriesModel>());
            }

            var safe = candidates
                .Where(item => item != null && item.TvdbId > 0)
                .GroupBy(item => item.TvdbId)
                .Where(group => group.All(item =>
                    MediaVision.Core.Parser.Parser.NormalizeImdbId(item.ImdbId?.Trim().ToLowerInvariant()) == imdbId &&
                    item.Year == group.First().Year &&
                    string.Equals(item.Title, group.First().Title,
                        StringComparison.OrdinalIgnoreCase)))
                .Select(group => group.First())
                .Where(item =>
                    !string.IsNullOrWhiteSpace(item.Title) &&
                    (series.TvdbId <= 0 || series.TvdbId == item.TvdbId) &&
                    (series.Year <= 0 || item.Year <= 0 || series.Year == item.Year) &&
                    (imdb.StartYear <= 0 || item.Year <= 0 || imdb.StartYear == item.Year))
                .OrderByDescending(item => item.TvdbId == series.TvdbId)
                .ThenBy(item => item.Title)
                .Take(60)
                .Select(item => new MetadataTitleReviewCandidate
                {
                    TvdbId = item.TvdbId,
                    Title = item.Title,
                    Year = item.Year,
                    ImdbId = imdbId,
                    VerificationToken = MakeToken(series, imdbId, imdbTitle,
                        imdb.StartYear, item)
                })
                .ToList();

            return new MetadataTitleReviewOptions
            {
                SeriesId = seriesId,
                Title = series.Title,
                ImdbId = imdbId,
                ImdbTitle = imdbTitle,
                ImdbYear = imdb.StartYear,
                Reason = safe.Count > 0 ?
                    "Confirm the TVDb title that refers to this IMDb Series." :
                    "No TVDb candidate has a consistent IMDb ID and year. Search by an alternate title or repair the TVDb link.",
                Candidates = safe
            };
        }

        [HttpPost("confirm")]
        public object Confirm([FromBody] MetadataTitleReviewConfirmRequest request)
        {
            if (request == null || request.SeriesId <= 0 || request.TvdbId <= 0 ||
                !request.Confirm || string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                throw new BadRequestException("Select and explicitly confirm a verified TVDb title.");
            }

            // Fetch live IMDb and TVDb evidence again, including any alternate
            // search term; never trust candidate names, IDs or years from UI.
            var options = Candidates(request.SeriesId, request.SearchTerm);
            var selected = options.Candidates.SingleOrDefault(
                item => item.TvdbId == request.TvdbId &&
                    string.Equals(item.VerificationToken, request.VerificationToken,
                        StringComparison.Ordinal));
            if (selected == null)
            {
                throw new BadRequestException(
                    "That TVDb title is no longer verified. Review current candidates.");
            }

            var series = _series.GetSeries(request.SeriesId);
            // Candidates() already fetched and token-bound fresh IMDb
            // evidence. Avoid a second, inconsistent provider read between
            // confirmation and persistence.
            if (series == null || series.MetadataSource != SeriesMetadataSource.Imdb ||
                string.IsNullOrWhiteSpace(options.ImdbTitle))
            {
                throw new BadRequestException("Series ownership changed. Review again.");
            }

            var previous = _store.GetApproved(request.SeriesId);
            var mapping = new SeriesMetadataVerifiedTitleMapping
            {
                SeriesId = series.Id,
                ImdbId = options.ImdbId,
                TvdbId = selected.TvdbId,
                LocalTitle = series.Title,
                ImdbTitle = options.ImdbTitle,
                TvdbTitle = selected.Title,
                ImdbYear = options.ImdbYear,
                TvdbYear = selected.Year,
                UpdatedAtUtc = DateTime.UtcNow
            };

            _store.SaveApproved(mapping);
            var converted = false;
            try
            {
                var preview = _conversion.Preview(series.Id, SeriesMetadataSource.Tvdb);
                if (!preview.CanConvert ||
                    preview.TvdbId != selected.TvdbId ||
                    string.IsNullOrWhiteSpace(preview.VerificationToken))
                {
                    throw new InvalidOperationException(
                        "Identity or episode evidence changed. Review this Series again.");
                }

                _conversion.Convert(series.Id, SeriesMetadataSource.Tvdb,
                    preview.VerificationToken);
                converted = true;
                _store.Resolve(series.Id, SeriesMetadataSource.Tvdb);
                return new { seriesId = series.Id, status = "converted",
                    tvdbId = selected.TvdbId };
            }
            catch
            {
                // Conversion may already have committed even if removing
                // the obsolete review row later fails. Keep its approved
                // alias; only revert a tentative, uncommitted identity.
                if (!converted)
                {
                    _store.RemoveApproved(series.Id, mapping.ImdbId, mapping.TvdbId);
                    if (previous != null)
                    {
                        _store.SaveApproved(previous);
                    }
                }

                throw;
            }
        }

        private static string MakeToken(
            SeriesModel series, string imdbId, string imdbTitle,
            int imdbYear, SeriesModel tvdb)
        {
            var data = new
            {
                series.Id, series.Title, series.Year, series.MetadataSource,
                LocalImdbId = series.ImdbId,
                LocalTvdbId = series.TvdbId,
                ImdbId = imdbId, ImdbTitle = imdbTitle, ImdbYear = imdbYear,
                TargetTvdbId = tvdb.TvdbId,
                TvdbTitle = tvdb.Title, TvdbYear = tvdb.Year
            };
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
    }
}
