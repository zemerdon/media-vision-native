using MediaVision.Core.Tv;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    public class SeriesImdbConversionRequest
    {
        public int SeriesId { get; set; }
        public string ImdbId { get; set; }
        public bool Confirm { get; set; }
    }

    [V3ApiController("series/imdb-conversion")]
    public class SeriesImdbConversionController : Controller
    {
        private readonly ISeriesImdbConversionService _conversion;

        public SeriesImdbConversionController(ISeriesImdbConversionService conversion)
        {
            _conversion = conversion;
        }

        [HttpGet("preview")]
        public ActionResult<SeriesImdbConversionPreview> Preview([FromQuery] int seriesId, [FromQuery] string imdbId)
        {
            if (seriesId <= 0)
            {
                throw new BadRequestException("A valid Series ID is required.");
            }

            return _conversion.Preview(seriesId, imdbId);
        }

        [HttpPost("apply")]
        public ActionResult<SeriesResource> Convert([FromBody] SeriesImdbConversionRequest request)
        {
            if (request == null || request.SeriesId <= 0 || !request.Confirm || string.IsNullOrWhiteSpace(request.ImdbId))
            {
                throw new BadRequestException("Confirm the exact Series and IMDb ID before conversion.");
            }

            var preview = _conversion.Preview(request.SeriesId, request.ImdbId);
            if (!preview.CanConvert)
            {
                throw new BadRequestException(string.Join(" ", preview.Blockers));
            }

            var updated = _conversion.Convert(request.SeriesId, request.ImdbId);
            return updated.ToResource();
        }
    }
}
