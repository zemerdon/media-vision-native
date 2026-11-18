using System.Linq;
using MediaVision.Core.LibraryOptimization;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.LibraryOptimization
{
    // Domain-owned, observational endpoints only. No download or replace actions.
    [V3ApiController("series/libraryoptimizerqueue")]
    public sealed class SeriesLibraryOptimizerQueueController : Controller
    {
        private readonly ISeriesLibraryOptimizerQueueService _queue;

        public SeriesLibraryOptimizerQueueController(ISeriesLibraryOptimizerQueueService queue)
        {
            _queue = queue;
        }

        [HttpGet]
        public IActionResult Jobs()
        {
            return Ok(_queue.AllJobs().OrderByDescending(x => x.CreatedAtUtc).Take(500)
                .Select(x => new { x.Id, x.ProfileId, x.LocalMediaId, State = x.State.ToString(), x.Reason, x.CreatedAtUtc }).ToList());
        }

        [HttpGet("exceptions")]
        public IActionResult Exceptions()
        {
            return Ok(_queue.AllExceptions().OrderByDescending(x => x.CreatedAtUtc).Take(500)
                .Select(x => new { x.Id, x.JobId, x.ProfileId, x.LocalMediaId, Disposition = x.Disposition.ToString(), x.Reason, x.CreatedAtUtc }).ToList());
        }
    }

    [V3ApiController("movie/libraryoptimizerqueue")]
    public sealed class MovieLibraryOptimizerQueueController : Controller
    {
        private readonly IMovieLibraryOptimizerQueueService _queue;

        public MovieLibraryOptimizerQueueController(IMovieLibraryOptimizerQueueService queue)
        {
            _queue = queue;
        }

        [HttpGet]
        public IActionResult Jobs()
        {
            return Ok(_queue.AllJobs().OrderByDescending(x => x.CreatedAtUtc).Take(500)
                .Select(x => new { x.Id, x.ProfileId, x.LocalMediaId, State = x.State.ToString(), x.Reason, x.CreatedAtUtc }).ToList());
        }

        [HttpGet("exceptions")]
        public IActionResult Exceptions()
        {
            return Ok(_queue.AllExceptions().OrderByDescending(x => x.CreatedAtUtc).Take(500)
                .Select(x => new { x.Id, x.JobId, x.ProfileId, x.LocalMediaId, Disposition = x.Disposition.ToString(), x.Reason, x.CreatedAtUtc }).ToList());
        }
    }
}
