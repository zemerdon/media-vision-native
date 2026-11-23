using System;
using MediaVision.Core.MediaFiles.Commands;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies;
using MediaVision.Core.Tv;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Bazarr
{
    /// <summary>
    /// Only Bazarr's subtitle metadata rescan commands are supported.
    /// Never forward arbitrary commands, cross manager identifiers, or
    /// download/import actions through the compatibility base URLs.
    /// </summary>
    [V3ApiController("bazarr")]
    public sealed class BazarrRescanController : Controller
    {
        private readonly IManageCommandQueue _queue;
        private readonly ISeriesService _series;
        private readonly IMovieService _movies;

        public BazarrRescanController(
            IManageCommandQueue queue,
            ISeriesService series,
            IMovieService movies)
        {
            _queue = queue;
            _series = series;
            _movies = movies;
        }

        [HttpPost("sonarr/command")]
        [Consumes("application/json")]
        public IActionResult RescanSeries([FromBody] BazarrRescanResource request)
        {
            if (request == null ||
                !string.Equals(request.Name, "RescanSeries", StringComparison.Ordinal) ||
                request.SeriesId.GetValueOrDefault() <= 0 || request.MovieId.HasValue)
            {
                return BadRequest();
            }

            _series.GetSeries(request.SeriesId.Value);
            var command = _queue.Push(new RescanSeriesCommand(request.SeriesId.Value),
                trigger: CommandTrigger.Manual);
            return Accepted(new { command.Id, Name = "RescanSeries" });
        }

        [HttpPost("radarr/command")]
        [Consumes("application/json")]
        public IActionResult RescanMovie([FromBody] BazarrRescanResource request)
        {
            if (request == null ||
                !string.Equals(request.Name, "RescanMovie", StringComparison.Ordinal) ||
                request.MovieId.GetValueOrDefault() <= 0 || request.SeriesId.HasValue)
            {
                return BadRequest();
            }

            _movies.GetMovie(request.MovieId.Value);
            var command = _queue.Push(new RescanMovieCommand(request.MovieId.Value),
                trigger: CommandTrigger.Manual);
            return Accepted(new { command.Id, Name = "RescanMovie" });
        }
    }

    public sealed class BazarrRescanResource
    {
        public string Name { get; set; }
        public int? SeriesId { get; set; }
        public int? MovieId { get; set; }
    }
}
