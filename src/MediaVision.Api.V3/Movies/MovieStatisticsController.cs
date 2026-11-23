using MediaVision.Core.Movies.Statistics;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/statistics")]
    public class MovieStatisticsController : Controller
    {
        private readonly IMovieStatisticsService _statisticsService;

        public MovieStatisticsController(IMovieStatisticsService statisticsService)
        {
            _statisticsService = statisticsService;
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieStatisticsResource GetStatistics()
        {
            return MovieStatisticsResourceMapper.ToResource(
                _statisticsService.GetLibraryStatistics());
        }
    }
}
