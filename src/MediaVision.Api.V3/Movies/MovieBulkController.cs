using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/bulk")]
    public class MovieBulkController : Controller
    {
        private readonly IMovieService _movieService;
        private readonly IMovieRefreshService _movieRefreshService;
        private readonly IMovieQualityProfileService _movieQualityProfileService;
        private readonly IRenameMovieFileService _renameMovieFileService;
        private readonly IMovieDeletionService _movieDeletionService;

        public MovieBulkController(
            IMovieService movieService,
            IMovieRefreshService movieRefreshService,
            IMovieQualityProfileService movieQualityProfileService,
            IRenameMovieFileService renameMovieFileService,
            IMovieDeletionService movieDeletionService)
        {
            _movieService = movieService;
            _movieRefreshService = movieRefreshService;
            _movieQualityProfileService = movieQualityProfileService;
            _renameMovieFileService = renameMovieFileService;
            _movieDeletionService = movieDeletionService;
        }

        [HttpPost("refresh")]
        public void Refresh([FromBody] MovieBulkResource resource)
        {
            var failures = new List<int>();
            foreach (var movieId in resource.MovieIds.Distinct())
            {
                try
                {
                    _movieRefreshService.RefreshMovie(movieId);
                }
                catch (Exception)
                {
                    // Individual provider failures must not stop the
                    // remaining Movie refreshes. Final response signals
                    // partial failure; each title's cause is in server logs.
                    failures.Add(movieId);
                }
            }

            if (failures.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Movie refresh failed for {failures.Count} of {resource.MovieIds.Count} titles. Movie IDs: " +
                    string.Join(", ", failures.Take(20)));
            }
        }

        [HttpPut]
        public void Update([FromBody] MovieBulkResource resource)
        {
            if (resource.QualityProfileId.HasValue)
            {
                _movieQualityProfileService.Get(resource.QualityProfileId.Value);
            }

            foreach (var movieId in resource.MovieIds)
            {
                var movie = _movieService.GetMovie(movieId);

                if (resource.Monitored.HasValue)
                {
                    movie.Monitored = resource.Monitored.Value;
                }

                if (resource.QualityProfileId.HasValue)
                {
                    movie.QualityProfileId = resource.QualityProfileId.Value;
                }

                if (resource.MinimumAvailability.HasValue)
                {
                    movie.MinimumAvailability = resource.MinimumAvailability.Value;
                }

                if (resource.Tags != null)
                {
                    ApplyTags(movie, resource.Tags, resource.ApplyTags);
                }

                _movieService.UpdateMovie(movie);
            }
        }

        [HttpPost("rename")]
        public void Rename([FromBody] MovieBulkResource resource)
        {
            foreach (var movieId in resource.MovieIds)
            {
                _renameMovieFileService.RenameMovie(movieId);
            }
        }

        [HttpPost("delete")]
        public void Delete([FromBody] MovieBulkResource resource)
        {
            foreach (var movieId in resource.MovieIds)
            {
                _movieDeletionService.DeleteMovie(movieId, resource.DeleteFiles);
            }
        }

        private static void ApplyTags(Movie movie, HashSet<int> tags, string applyTags)
        {
            movie.Tags ??= new HashSet<int>();

            switch (applyTags?.ToLowerInvariant())
            {
                case "add":
                    movie.Tags.UnionWith(tags);
                    break;

                case "remove":
                    movie.Tags.ExceptWith(tags);
                    break;

                case "replace":
                case null:
                case "":
                    movie.Tags = new HashSet<int>(tags);
                    break;

                default:
                    throw new ArgumentException($"Unsupported Movie tag operation: {applyTags}");
            }
        }
    }
}
