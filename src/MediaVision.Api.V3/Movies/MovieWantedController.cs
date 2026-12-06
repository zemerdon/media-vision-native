using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/wanted")]
    public class MovieWantedController : Controller
    {
        private readonly IMovieService _movieService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IMovieCustomFormatService _customFormatService;

        public MovieWantedController(
            IMovieService movieService,
            IMovieFileService movieFileService,
            IMovieQualityProfileService qualityProfileService,
            IMovieCustomFormatService customFormatService)
        {
            _movieService = movieService;
            _movieFileService = movieFileService;
            _qualityProfileService = qualityProfileService;
            _customFormatService = customFormatService;
        }

        [HttpGet("missing")]
        [Produces("application/json")]
        public List<MovieWantedResource> GetMissing()
        {
            var filesByMovie = _movieFileService.GetAllFiles()
                .GroupBy(file => file.MovieId)
                .ToDictionary(group => group.Key, group => group.ToList());

            return _movieService.GetAllMovies()
                .Where(movie => movie.Monitored)
                .Where(movie => !filesByMovie.TryGetValue(movie.Id, out var files) || files.Count == 0)
                .OrderBy(movie => movie.SortTitle)
                .Select(movie => ToResource(movie))
                .ToList();
        }

        [HttpGet("cutoff")]
        [Produces("application/json")]
        public List<MovieWantedResource> GetCutoffUnmet()
        {
            var filesByMovie = _movieFileService.GetAllFiles()
                .GroupBy(file => file.MovieId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var profiles = _qualityProfileService.All()
                .ToDictionary(profile => profile.Id);

            var result = new List<MovieWantedResource>();

            foreach (var movie in _movieService.GetAllMovies()
                         .Where(movie => movie.Monitored)
                         .OrderBy(movie => movie.SortTitle))
            {
                if (!filesByMovie.TryGetValue(movie.Id, out var files) || files.Count == 0)
                {
                    continue;
                }

                if (!profiles.TryGetValue(movie.QualityProfileId, out var profile))
                {
                    continue;
                }

                var evaluated = files
                    .Select(file => Evaluate(profile, file))
                    .OrderByDescending(item => item.QualityIndex)
                    .ThenByDescending(item => item.CustomFormatScore)
                    .ToList();

                if (evaluated.Any(item => !item.CutoffNotMet))
                {
                    continue;
                }

                var best = evaluated.First();
                result.Add(ToResource(movie, best.File, best.CustomFormatScore, true));
            }

            return result;
        }

        private Evaluation Evaluate(QualityProfile profile, MovieFile file)
        {
            if (file?.Quality?.Quality == null)
            {
                return new Evaluation(file, 0, 0, true);
            }

            var customFormats = _customFormatService
                .GetByIds(file.CustomFormatIds ?? new List<int>())
                .Cast<CustomFormat>()
                .ToList();

            var qualityIndex = profile.GetIndex(file.Quality.Quality, true);
            var customFormatScore = profile.CalculateCustomFormatScore(customFormats);

            var cutoff = profile.UpgradeAllowed
                ? profile.Cutoff
                : profile.FirststAllowedQuality().Id;

            var qualityCutoffNotMet =
                new QualityModelComparer(profile).Compare(file.Quality.Quality.Id, cutoff) < 0;

            var formatCutoff = profile.UpgradeAllowed
                ? profile.CutoffFormatScore
                : profile.MinFormatScore;

            var customFormatCutoffNotMet = customFormatScore < formatCutoff;

            return new Evaluation(
                file,
                (qualityIndex.Index * 1000) + qualityIndex.GroupIndex,
                customFormatScore,
                qualityCutoffNotMet || customFormatCutoffNotMet);
        }

        private static MovieWantedResource ToResource(
            Movie movie,
            MovieFile file = null,
            int customFormatScore = 0,
            bool qualityCutoffNotMet = false)
        {
            return new MovieWantedResource
            {
                Id = movie.Id,
                Title = movie.Title,
                SortTitle = movie.SortTitle,
                Year = movie.Year,
                Monitored = movie.Monitored,
                QualityProfileId = movie.QualityProfileId,
                MovieFileId = file?.Id ?? 0,
                Quality = file?.Quality,
                RelativePath = file?.RelativePath,
                Size = file?.Size ?? 0,
                CustomFormatScore = customFormatScore,
                QualityCutoffNotMet = qualityCutoffNotMet
            };
        }

        private sealed class Evaluation
        {
            public Evaluation(
                MovieFile file,
                int qualityIndex,
                int customFormatScore,
                bool cutoffNotMet)
            {
                File = file;
                QualityIndex = qualityIndex;
                CustomFormatScore = customFormatScore;
                CutoffNotMet = cutoffNotMet;
            }

            public MovieFile File { get; }
            public int QualityIndex { get; }
            public int CustomFormatScore { get; }
            public bool CutoffNotMet { get; }
        }
    }
}
