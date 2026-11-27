using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.AutoTagging;
using MediaVision.Core.Movies.MediaManagement;

namespace MediaVision.Core.Movies
{
    public interface IMovieService
    {
        Movie GetMovie(int movieId);
        List<Movie> GetAllMovies();
        Movie AddMovie(Movie movie);
        Movie UpdateMovie(Movie movie);
        Movie FindByImdbId(string imdbId);
        Movie FindByTmdbId(int tmdbId);
        Movie FindByPath(string path);
        List<Movie> FindByTitle(string cleanTitle);
        Dictionary<int, List<int>> GetAllMovieTags();
        List<Movie> AllForTag(int tagId);
    }

    public class MovieService :
        IMovieService,
        IHandle<MovieFileDeletedEvent>
    {
        private readonly IMovieRepository _movieRepository;
        private readonly IMovieMediaManagementConfigService _mediaManagementConfigService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieAutoTaggingService _autoTaggingService;

        public MovieService(
            IMovieRepository movieRepository,
            IMovieMediaManagementConfigService mediaManagementConfigService,
            IMovieFileService movieFileService,
            IMovieAutoTaggingService autoTaggingService)
        {
            _movieRepository = movieRepository;
            _mediaManagementConfigService = mediaManagementConfigService;
            _movieFileService = movieFileService;
            _autoTaggingService = autoTaggingService;
        }

        public Movie GetMovie(int movieId)
        {
            return _movieRepository.Get(movieId);
        }

        public List<Movie> GetAllMovies()
        {
            return _movieRepository.All().ToList();
        }

        public Movie AddMovie(Movie movie)
        {
            UpdateAutoTaggingTags(movie);
            _movieRepository.Insert(movie);
            return movie;
        }

        public Movie UpdateMovie(Movie movie)
        {
            UpdateAutoTaggingTags(movie);
            return _movieRepository.Update(movie);
        }

        public bool UpdateAutoTaggingTags(Movie movie)
        {
            var changes = _autoTaggingService.GetTagChanges(movie);
            var changed = false;

            foreach (var tag in changes.TagsToRemove)
            {
                if (movie.Tags.Remove(tag))
                {
                    changed = true;
                }
            }

            foreach (var tag in changes.TagsToAdd)
            {
                if (movie.Tags.Add(tag))
                {
                    changed = true;
                }
            }

            return changed;
        }

        public Movie FindByImdbId(string imdbId)
        {
            return _movieRepository.FindByImdbId(imdbId);
        }

        public Movie FindByTmdbId(int tmdbId)
        {
            return _movieRepository.FindByTmdbId(tmdbId);
        }

        public Movie FindByPath(string path)
        {
            return _movieRepository.FindByPath(path);
        }

        public List<Movie> FindByTitle(string cleanTitle)
        {
            return _movieRepository.FindByTitle(cleanTitle);
        }

        public Dictionary<int, List<int>> GetAllMovieTags()
        {
            return GetAllMovies().ToDictionary(
                movie => movie.Id,
                movie => movie.Tags?.ToList() ?? new List<int>());
        }

        public List<Movie> AllForTag(int tagId)
        {
            return GetAllMovies()
                .Where(movie => movie.Tags != null && movie.Tags.Contains(tagId))
                .ToList();
        }

        public void Handle(MovieFileDeletedEvent message)
        {
            if (message.Reason == DeleteMediaFileReason.Upgrade)
            {
                return;
            }

            var config =
                _mediaManagementConfigService.GetConfig() ??
                MovieMediaManagementConfig.Default;

            if (!config.AutoUnmonitorPreviouslyDownloadedMovies ||
                _movieFileService.GetFilesByMovie(message.MovieFile.MovieId).Any())
            {
                return;
            }

            var movie = GetMovie(message.MovieFile.MovieId);
            if (!movie.Monitored)
            {
                return;
            }

            movie.Monitored = false;
            UpdateMovie(movie);
        }
    }
}
