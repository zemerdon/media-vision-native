using System.Collections.Generic;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    public sealed class SeriesTvdbAirDateFallbackRequest
    {
        public int SeriesId { get; set; }
        public int EpisodeId { get; set; }
        public bool Confirm { get; set; }
        public string VerificationToken { get; set; }
    }

    /// <summary>
    /// Strictly Series-owned date-only review. This controller cannot
    /// change MetadataSource, titles, monitoring, numbering or media files.
    /// </summary>
    [V3ApiController("series/tvdb-airdate-fallback")]
    public sealed class SeriesTvdbAirDateFallbackController : Controller
    {
        private readonly ITvdbAirDateFallbackReviewService _review;

        public SeriesTvdbAirDateFallbackController(ITvdbAirDateFallbackReviewService review)
        {
            _review = review;
        }

        [HttpGet]
        public List<TvdbAirDateFallbackSummary> List()
        {
            return _review.List();
        }

        [HttpGet("preview")]
        public TvdbAirDateFallbackPreview Preview([FromQuery] int seriesId)
        {
            if (seriesId <= 0)
            {
                throw new BadRequestException("An IMDb-owned Series is required.");
            }

            return _review.Preview(seriesId);
        }

        [HttpGet("history")]
        public List<TvdbAirDateFallbackHistory> History([FromQuery] int seriesId)
        {
            if (seriesId <= 0)
            {
                throw new BadRequestException("A Series ID is required.");
            }

            return _review.History(seriesId);
        }

        [HttpPost("apply")]
        public object Apply([FromBody] SeriesTvdbAirDateFallbackRequest request)
        {
            if (request == null ||
                !request.Confirm ||
                request.SeriesId <= 0 ||
                request.EpisodeId <= 0 ||
                string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                throw new BadRequestException("Explicit confirmation of the current TVDb date candidate is required.");
            }

            _review.Apply(request.SeriesId, request.EpisodeId, request.VerificationToken);
            return new { updated = true, manager = "series", metadataOwner = "imdb", dateSource = "tvdb" };
        }

        [HttpPost("undo")]
        public object Undo([FromBody] SeriesTvdbAirDateFallbackRequest request)
        {
            if (request == null || !request.Confirm ||
                request.SeriesId <= 0 || request.EpisodeId <= 0)
            {
                throw new BadRequestException("Explicit confirmation is required to undo a TVDb date approval.");
            }

            _review.Undo(request.SeriesId, request.EpisodeId);
            return new { updated = true, manager = "series", metadataOwner = "imdb" };
        }
    }
}
