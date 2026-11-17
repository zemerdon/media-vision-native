using System.Collections.Generic;
using System.Linq;
using MediaVision.Api.V3.Series;
using MediaVision.Core.Tv;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Bazarr
{
    /// <summary>
    /// Bazarr's Sonarr reader assumes images and alternateTitles are arrays.
    /// Native Media Vision Series endpoints and all Series identity metadata
    /// are left intact; only this read-only projection normalizes nulls.
    /// </summary>
    [V3ApiController("bazarr/series")]
    public sealed class BazarrSeriesController : Controller
    {
        private readonly ISeriesService _series;

        public BazarrSeriesController(ISeriesService series)
        {
            _series = series;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<SeriesResource> AllSeries()
        {
            return _series.GetAllSeries().Select(ToBazarrResource).ToList();
        }

        [HttpGet("{id:int}")]
        [Produces("application/json")]
        public ActionResult<SeriesResource> GetSeries(int id)
        {
            var series = _series.GetAllSeries().FirstOrDefault(item => item.Id == id);
            return series == null ? NotFound() : ToBazarrResource(series);
        }

        public static SeriesResource ToBazarrResource(MediaVision.Core.Tv.Series series)
        {
            var resource = series.ToResource();
            resource.Images = (resource.Images ?? new List<MediaVision.Core.MediaCover.MediaCover>())
                .Where(image => !string.IsNullOrWhiteSpace(image?.Url))
                .ToList();
            resource.AlternateTitles ??= new List<AlternateTitleResource>();
            resource.Tags ??= new HashSet<int>();
            return resource;
        }
    }
}
