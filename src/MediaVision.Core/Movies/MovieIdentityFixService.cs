using System;
using System.Text.RegularExpressions;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IMovieIdentityFixService
    {
        Movie Fix(int movieId, string expectedImdbId, string verifiedImdbId);
    }

    // This is explicitly Movies-owned. A manual, verified IMDb identity
    // correction must not import, rescan, move or rename any media files.
    public class MovieIdentityFixService : IMovieIdentityFixService
    {
        private readonly IMovieService _movies;
        private readonly IMovieRepository _repository;
        private readonly IMovieImdbMetadataLookup _imdb;
        private readonly Logger _logger;

        public MovieIdentityFixService(
            IMovieService movies,
            IMovieRepository repository,
            IMovieImdbMetadataLookup imdb,
            Logger logger)
        {
            _movies = movies;
            _repository = repository;
            _imdb = imdb;
            _logger = logger;
        }

        public Movie Fix(int movieId, string expectedImdbId, string verifiedImdbId)
        {
            if (movieId <= 0 ||
                !Regex.IsMatch(
                    verifiedImdbId ?? string.Empty,
                    @"^tt[0-9]{7,12}$",
                    RegexOptions.IgnoreCase))
            {
                throw new InvalidOperationException("Select a valid IMDb Movie identity.");
            }

            var movie = _movies.GetMovie(movieId);
            if (!string.Equals(
                movie.ImdbId ?? string.Empty,
                expectedImdbId ?? string.Empty,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Movie identity changed since you opened Fix Match. Reload and retry.");
            }

            var identity = verifiedImdbId.ToLowerInvariant();
            var remote = _imdb.GetTitle(identity);
            if (remote == null ||
                !string.Equals(
                    ImdbTsvReader.FormatTconst(remote.Tconst),
                    identity,
                    StringComparison.OrdinalIgnoreCase) ||
                remote.TitleType is not ("movie" or "tvMovie" or "video" or
                    "short" or "tvShort" or "tvSpecial") ||
                string.IsNullOrWhiteSpace(remote.PrimaryTitle) ||
                remote.StartYear <= 0)
            {
                throw new InvalidOperationException(
                    "Selected IMDb identity is not a verified Movie with a title and year.");
            }

            var other = _movies.FindByImdbId(identity);
            if (other != null && other.Id != movieId)
            {
                throw new InvalidOperationException(
                    "The selected IMDb Movie already belongs to another Movie record.");
            }

            if (string.Equals(movie.ImdbId, identity, StringComparison.OrdinalIgnoreCase) &&
                movie.MetadataSource == MovieMetadataSource.Imdb &&
                movie.Title == remote.PrimaryTitle && movie.Year == remote.StartYear)
            {
                return movie;
            }

            var original = movie.ImdbId;
            if (!_repository.TryFixImdbIdentity(
                    movie,
                    identity,
                    remote.PrimaryTitle.Trim(),
                    string.IsNullOrWhiteSpace(remote.OriginalTitle)
                        ? remote.PrimaryTitle.Trim() : remote.OriginalTitle.Trim(),
                    remote.PrimaryTitle.CleanMovieTitle(),
                    remote.StartYear))
            {
                throw new InvalidOperationException(
                    "Movie or settings changed before the identity correction was saved. Reload and retry.");
            }

            _logger.Info(
                "Operator verified Movie {0} IMDb identity {1} -> {2}. " +
                "Movie files, paths, monitoring, profile and original TMDB reference preserved.",
                movieId,
                original,
                identity);
            return movie;
        }
    }
}
