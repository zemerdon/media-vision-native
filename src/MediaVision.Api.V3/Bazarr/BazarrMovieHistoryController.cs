using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Api.V3.Movies;
using MediaVision.Core.Download.History;
using MediaVision.Core.Movies;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Bazarr
{
    /// <summary>
    /// Bazarr's optional AVISTAZ/CinemaZ refiner requires a paginated
    /// Radarr history response with records, while native Movie history
    /// intentionally remains a list. Never mix Series download history.
    /// </summary>
    [V3ApiController("bazarr/movie-history")]
    public sealed class BazarrMovieHistoryController : Controller
    {
        private readonly IDownloadHistoryRepository _history;
        private readonly IMovieService _movies;

        public BazarrMovieHistoryController(
            IDownloadHistoryRepository history,
            IMovieService movies)
        {
            _history = history;
            _movies = movies;
        }

        [HttpGet]
        [Produces("application/json")]
        public ActionResult<BazarrMovieHistoryResponse> GetHistory(
            int movieIds,
            int? eventType = null,
            int page = 1,
            int pageSize = 20)
        {
            if (movieIds <= 0 || page <= 0 || pageSize <= 0)
            {
                return BadRequest();
            }

            // Movie-owned lookups only. No Series history/state fallback.
            _movies.GetMovie(movieIds);
            return BazarrMovieHistoryResponse.FromOwnedMovieHistory(
                _history.FindByMovieId(movieIds),
                movieIds,
                eventType,
                page,
                pageSize);
        }
    }

    public sealed class BazarrMovieHistoryResponse
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalRecords { get; set; }
        public string SortKey { get; set; }
        public string SortDirection { get; set; }
        public List<MovieHistoryResource> Records { get; set; }

        public static BazarrMovieHistoryResponse FromOwnedMovieHistory(
            IEnumerable<DownloadHistory> entries,
            int movieId,
            int? eventType,
            int page = 1,
            int pageSize = 20)
        {
            var size = Math.Clamp(pageSize, 1, 100);
            var matched = (entries ?? Enumerable.Empty<DownloadHistory>())
                .Where(entry => entry != null &&
                                entry.MovieId == movieId &&
                                entry.SeriesId == 0 &&
                                (!eventType.HasValue || (int)entry.EventType == eventType.Value))
                .OrderByDescending(entry => entry.Date)
                .ToList();

            return new BazarrMovieHistoryResponse
            {
                Page = page,
                PageSize = size,
                TotalRecords = matched.Count,
                SortKey = "date",
                SortDirection = "descending",
                Records = matched.Skip((page - 1) * size).Take(size).Select(entry =>
                {
                    var resource = entry.ToResource();
                    resource.Data ??= new Dictionary<string, string>();
                    return resource;
                }).ToList()
            };
        }
    }
}
