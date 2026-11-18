using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Blocklisting;
using MediaVision.Http;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/blocklist")]
    public class MovieBlocklistController : Controller
    {
        private readonly IMovieBlocklistService _blocklistService;
        private readonly IMovieService _movieService;

        public MovieBlocklistController(
            IMovieBlocklistService blocklistService,
            IMovieService movieService)
        {
            _blocklistService = blocklistService;
            _movieService = movieService;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieBlocklistResource> GetBlocklist(int? movieId = null)
        {
            var items = movieId.HasValue
                ? _blocklistService.GetByMovieId(movieId.Value)
                : _blocklistService.GetAll();

            var movies = _movieService.GetAllMovies().ToDictionary(movie => movie.Id);

            return items.Select(item =>
            {
                movies.TryGetValue(item.MovieId, out var movie);

                return new MovieBlocklistResource
                {
                    Id = item.Id,
                    MovieId = item.MovieId,
                    MovieTitle = movie?.Title,
                    MovieYear = movie?.Year ?? 0,
                    DownloadId = item.DownloadId,
                    SourceTitle = item.SourceTitle,
                    Quality = item.Quality,
                    Date = item.Date,
                    PublishedDate = item.PublishedDate,
                    Size = item.Size,
                    Protocol = item.Protocol,
                    Indexer = item.Indexer,
                    Message = item.Message,
                    Source = item.Source,
                    TorrentInfoHash = item.TorrentInfoHash,
                    ReleaseSource = item.ReleaseSource
                };
            }).ToList();
        }

        [RestDeleteById]
        public void DeleteBlocklist(int id)
        {
            _blocklistService.Delete(id);
        }
    }
}
