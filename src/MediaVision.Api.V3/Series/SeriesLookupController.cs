using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Organizer;
using MediaVision.Core.SeriesStats;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    [V3ApiController("series/lookup")]
    public class SeriesLookupController : Controller
    {
        private readonly ISearchForNewSeries _searchProxy;
        private readonly IBuildFileNames _fileNameBuilder;
        private readonly IMapCoversToLocal _coverMapper;

        public SeriesLookupController(ISearchForNewSeries searchProxy, IBuildFileNames fileNameBuilder, IMapCoversToLocal coverMapper)
        {
            _searchProxy = searchProxy;
            _fileNameBuilder = fileNameBuilder;
            _coverMapper = coverMapper;
        }

        [HttpGet]
        public IEnumerable<SeriesResource> Search(
            [FromQuery] string term,
            [FromQuery] bool importMode = false,
            [FromQuery] bool independentVerification = false,
            [FromQuery] string seasonNumbers = null)
        {
            if (term.IsNullOrWhiteSpace())
            {
                throw new BadRequestException("term must be provided");
            }

            var observed = (seasonNumbers ?? string.Empty).Split(',').Take(128)
                .Select(value => int.TryParse(value, out var number) ? number : 0)
                .Where(number => number > 0 && number <= 99)
                .Distinct().Take(99).ToArray();
            var seriesResults = independentVerification
                ? _searchProxy.SearchForNewSeriesIndependent(term)
                : importMode
                    ? _searchProxy.SearchForNewSeriesImport(term, observed)
                    : _searchProxy.SearchForNewSeries(term);
            return MapToResource(seriesResults);
        }

        private IEnumerable<SeriesResource> MapToResource(IEnumerable<MediaVision.Core.Tv.Series> series)
        {
            foreach (var currentSeries in series)
            {
                var resource = currentSeries.ToResource();

                _coverMapper.ConvertToLocalUrls(resource.Id, resource.Images, resource.Added);

                var poster = currentSeries.Images.FirstOrDefault(c => c.CoverType == MediaCoverTypes.Poster);

                if (poster != null)
                {
                    resource.RemotePoster = poster.RemoteUrl;
                }

                resource.Folder = _fileNameBuilder.GetSeriesFolder(currentSeries);
                resource.Statistics = new SeriesStatistics().ToResource(resource.Seasons);

                yield return resource;
            }
        }
    }
}
