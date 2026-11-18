using System.Linq;
using MediaVision.Core.Movies;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Parser
{
    public interface IMovieParsingService
    {
        RemoteMovie Map(ParsedMovieInfo parsedMovieInfo, string imdbId = null);
        RemoteMovie ParseAndMap(string title, string imdbId = null);
    }

    public class MovieParsingService : IMovieParsingService
    {
        private readonly IMovieService _movieService;
        private readonly Logger _logger;

        public MovieParsingService(IMovieService movieService, Logger logger)
        {
            _movieService = movieService;
            _logger = logger;
        }

        public RemoteMovie ParseAndMap(string title, string imdbId = null)
        {
            return Map(MovieTitleParser.ParseTitle(title), imdbId);
        }

        public RemoteMovie Map(ParsedMovieInfo parsedMovieInfo, string imdbId = null)
        {
            if (parsedMovieInfo == null)
            {
                return null;
            }

            var remoteMovie = new RemoteMovie
            {
                ParsedMovieInfo = parsedMovieInfo,
                Languages = parsedMovieInfo.Languages
            };

            var normalizedImdbId = string.IsNullOrWhiteSpace(imdbId)
                ? null
                : Parser.NormalizeImdbId(imdbId);

            if (normalizedImdbId == null && !string.IsNullOrWhiteSpace(parsedMovieInfo.ImdbId))
            {
                normalizedImdbId = Parser.NormalizeImdbId(parsedMovieInfo.ImdbId);
            }

            if (normalizedImdbId != null)
            {
                var movieByImdbId = _movieService.FindByImdbId(normalizedImdbId);
                if (movieByImdbId != null && YearMatches(parsedMovieInfo, movieByImdbId))
                {
                    remoteMovie.Movie = movieByImdbId;
                    remoteMovie.MatchType = MovieMatchType.ImdbId;
                    return remoteMovie;
                }
            }

            var cleanTitle = parsedMovieInfo.MovieTitle.CleanMovieTitle();
            var candidates = _movieService.FindByTitle(cleanTitle) ?? Enumerable.Empty<Movie>().ToList();

            if (parsedMovieInfo.Year > 0)
            {
                candidates = candidates.Where(movie => movie.Year == parsedMovieInfo.Year).ToList();
            }

            if (candidates.Count == 1)
            {
                remoteMovie.Movie = candidates.Single();
                remoteMovie.MatchType = MovieMatchType.Title;
                return remoteMovie;
            }

            _logger.Debug(
                "No unique local Movie match for '{0}' ({1}); candidates: {2}",
                parsedMovieInfo.MovieTitle,
                parsedMovieInfo.Year,
                candidates.Count);

            return remoteMovie;
        }

        private static bool YearMatches(ParsedMovieInfo parsedMovieInfo, Movie movie)
        {
            return parsedMovieInfo.Year <= 0 ||
                   movie.Year <= 0 ||
                   parsedMovieInfo.Year == movie.Year;
        }
    }
}
