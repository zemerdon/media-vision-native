using System.Linq;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.Tags;

namespace MediaVision.Core.Movies.Statistics
{
    public interface IMovieStatisticsService
    {
        MovieLibraryStatistics GetLibraryStatistics();
    }

    public class MovieStatisticsService : IMovieStatisticsService
    {
        private readonly IMovieService _movieService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IMovieTagService _tagService;

        public MovieStatisticsService(
            IMovieService movieService,
            IMovieFileService movieFileService,
            IMovieQualityProfileService qualityProfileService,
            IMovieTagService tagService)
        {
            _movieService = movieService;
            _movieFileService = movieFileService;
            _qualityProfileService = qualityProfileService;
            _tagService = tagService;
        }

        public MovieLibraryStatistics GetLibraryStatistics()
        {
            var movies = _movieService.GetAllMovies();
            var files = _movieFileService.GetAllFiles();
            var filesByMovie = files
                .GroupBy(file => file.MovieId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var downloadedMovieIds = filesByMovie
                .Where(pair => pair.Value.Count > 0)
                .Select(pair => pair.Key)
                .ToHashSet();

            var qualityProfileStatistics = _qualityProfileService.All()
                .OrderBy(profile => profile.Name)
                .Select(profile =>
                {
                    var profileMovieIds = movies
                        .Where(movie => movie.QualityProfileId == profile.Id)
                        .Select(movie => movie.Id)
                        .ToHashSet();
                    var profileFiles = files
                        .Where(file => profileMovieIds.Contains(file.MovieId))
                        .ToList();

                    return new MovieQualityProfileStatistics
                    {
                        QualityProfileId = profile.Id,
                        Name = profile.Name,
                        MovieCount = profileMovieIds.Count,
                        MovieFileCount = profileFiles.Count,
                        SizeOnDisk = profileFiles.Sum(file => file.Size)
                    };
                })
                .ToList();

            var qualityStatistics = files
                .Where(file => file.Quality?.Quality != null)
                .GroupBy(file => file.Quality.Quality.Id)
                .OrderBy(group => group.Key)
                .Select(group => new MovieQualityStatistics
                {
                    Quality = group.First().Quality.Quality,
                    MovieFileCount = group.Count(),
                    SizeOnDisk = group.Sum(file => file.Size)
                })
                .ToList();

            var tagStatistics = _tagService.All()
                .OrderBy(tag => tag.Label)
                .Select(tag =>
                {
                    var taggedMovieIds = movies
                        .Where(movie => movie.Tags?.Contains(tag.Id) == true)
                        .Select(movie => movie.Id)
                        .ToHashSet();
                    var taggedFiles = files
                        .Where(file => taggedMovieIds.Contains(file.MovieId))
                        .ToList();

                    return new MovieTagStatistics
                    {
                        TagId = tag.Id,
                        Label = tag.Label,
                        MovieCount = taggedMovieIds.Count,
                        MovieFileCount = taggedFiles.Count,
                        SizeOnDisk = taggedFiles.Sum(file => file.Size)
                    };
                })
                .ToList();

            return new MovieLibraryStatistics
            {
                MovieCount = movies.Count,
                MonitoredMovieCount = movies.Count(movie => movie.Monitored),
                DownloadedMovieCount = movies.Count(movie => downloadedMovieIds.Contains(movie.Id)),
                MissingMovieCount = movies.Count(
                    movie => movie.Monitored && !downloadedMovieIds.Contains(movie.Id)),
                MovieFileCount = files.Count,
                SizeOnDisk = files.Sum(file => file.Size),
                QualityProfileStatistics = qualityProfileStatistics,
                QualityStatistics = qualityStatistics,
                TagStatistics = tagStatistics
            };
        }
    }
}
