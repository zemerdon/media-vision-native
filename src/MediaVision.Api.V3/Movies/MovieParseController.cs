using MediaVision.Common.Extensions;
using MediaVision.Core.Parser;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/parse")]
    public class MovieParseController : Controller
    {
        private readonly IMovieParsingService _movieParsingService;

        public MovieParseController(IMovieParsingService movieParsingService)
        {
            _movieParsingService = movieParsingService;
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieParseResource Parse(string title, string imdbId = null)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return null;
            }

            var remoteMovie = _movieParsingService.ParseAndMap(title, imdbId);
            if (remoteMovie == null)
            {
                return new MovieParseResource
                {
                    Title = title
                };
            }

            return new MovieParseResource
            {
                Title = title,
                ParsedMovieTitle = remoteMovie.ParsedMovieInfo.MovieTitle,
                Year = remoteMovie.ParsedMovieInfo.Year,
                ImdbId = remoteMovie.ParsedMovieInfo.ImdbId,
                Quality = remoteMovie.ParsedMovieInfo.Quality,
                Languages = remoteMovie.Languages,
                ReleaseGroup = remoteMovie.ParsedMovieInfo.ReleaseGroup,
                MatchType = remoteMovie.MatchType,
                Movie = remoteMovie.Movie.ToResource()
            };
        }
    }
}
