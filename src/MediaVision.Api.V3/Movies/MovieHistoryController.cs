using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Download;
using MediaVision.Core.Download.History;
using MediaVision.Core.Movies;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/history")]
    public class MovieHistoryController : Controller
    {
        private readonly IDownloadHistoryRepository _historyRepository;
        private readonly IMovieService _movieService;
        private readonly IMovieFailedDownloadService _failedDownloadService;

        public MovieHistoryController(
            IDownloadHistoryRepository historyRepository,
            IMovieService movieService,
            IMovieFailedDownloadService failedDownloadService)
        {
            _historyRepository = historyRepository;
            _movieService = movieService;
            _failedDownloadService = failedDownloadService;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieHistoryResource> GetHistory(int? movieId = null, string downloadId = null)
        {
            IEnumerable<DownloadHistory> history;

            if (movieId.HasValue)
            {
                _movieService.GetMovie(movieId.Value);
                history = _historyRepository.FindByMovieId(movieId.Value);
            }
            else if (!string.IsNullOrWhiteSpace(downloadId))
            {
                history = _historyRepository.FindByDownloadId(downloadId)
                    .Where(item => item.MovieId > 0);
            }
            else
            {
                history = _historyRepository.All()
                    .Where(item => item.MovieId > 0)
                    .OrderByDescending(item => item.Date);
            }

            return history.Select(item => item.ToResource()).ToList();
        }

        [HttpDelete("clear")]
        public object ClearMovieHistory()
        {
            // Only historical Movies entries: no media, queue, blocklist,
            // Series history, or other manager configuration is changed.
            _historyRepository.ClearMovieHistory();
            return new { cleared = true, manager = "movie" };
        }

        [HttpPost("failed/{id:int}")]
        public object MarkAsFailed([FromRoute] int id)
        {
            _failedDownloadService.MarkAsFailed(id);
            return new { };
        }
    }
}
