using System.Collections.Generic;
using System.Linq;
using MediaVision.Api.V3.EpisodeFiles;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("moviefile")]
    public class MovieFileController : Controller
    {
        private readonly IMovieService _movieService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMovieCustomFormatCalculationService _customFormatCalculationService;
        private readonly IDeleteMovieFiles _movieFileDeletionService;
        private readonly IRenameMovieFileService _renameService;

        public MovieFileController(
            IMovieService movieService,
            IMovieFileService movieFileService,
            IMovieCustomFormatCalculationService customFormatCalculationService,
            IDeleteMovieFiles movieFileDeletionService,
            IRenameMovieFileService renameService)
        {
            _movieService = movieService;
            _movieFileService = movieFileService;
            _customFormatCalculationService = customFormatCalculationService;
            _movieFileDeletionService = movieFileDeletionService;
            _renameService = renameService;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieFileResource> GetFiles(int movieId)
        {
            _movieService.GetMovie(movieId);

            return _movieFileService.GetFilesByMovie(movieId)
                .Select(ToResource)
                .ToList();
        }

        [HttpPut("{id:int}/edition")]
        [Produces("application/json")]
        public MovieFileResource UpdateEdition(
            int id,
            [FromBody] MovieFileEditionUpdateResource resource)
        {
            var movieFile = _movieFileService.Get(id);
            var movie = _movieService.GetMovie(movieFile.MovieId);

            movieFile.Edition = string.IsNullOrWhiteSpace(resource?.Edition)
                ? null
                : resource.Edition.Trim();

            var customFormats = _customFormatCalculationService.ParseCustomFormat(
                movieFile,
                movie);

            movieFile.CustomFormatIds = customFormats
                .Select(format => format.Id)
                .ToList();

            return ToResource(_movieFileService.Update(movieFile));
        }

        [HttpPut("{id:int}/releasegroup")]
        [Produces("application/json")]
        public MovieFileResource UpdateReleaseGroup(
            int id,
            [FromBody] MovieFileReleaseGroupUpdateResource resource)
        {
            var movieFile = _movieFileService.Get(id);
            var movie = _movieService.GetMovie(movieFile.MovieId);

            movieFile.ReleaseGroup = string.IsNullOrWhiteSpace(resource?.ReleaseGroup)
                ? null
                : resource.ReleaseGroup.Trim();

            var customFormats = _customFormatCalculationService.ParseCustomFormat(
                movieFile,
                movie);

            movieFile.CustomFormatIds = customFormats
                .Select(format => format.Id)
                .ToList();

            return ToResource(_movieFileService.Update(movieFile));
        }

        [HttpDelete("{id:int}")]
        public object DeleteFile(int id)
        {
            var movieFile = _movieFileService.Get(id);
            var movie = _movieService.GetMovie(movieFile.MovieId);

            _movieFileDeletionService.DeleteMovieFile(movie, movieFile);

            return new { };
        }

        [HttpGet("rename")]
        [Produces("application/json")]
        public List<MovieRenamePreviewResource> GetRenamePreview(int movieId)
        {
            return _renameService.GetRenamePreviews(movieId)
                .Select(preview => new MovieRenamePreviewResource
                {
                    MovieId = preview.MovieId,
                    MovieFileId = preview.MovieFileId,
                    ExistingPath = preview.ExistingPath,
                    NewPath = preview.NewPath
                })
                .ToList();
        }

        [HttpPost("rename")]
        [Produces("application/json")]
        public List<MovieFileResource> Rename(
            int movieId,
            [FromBody] MovieRenameRequestResource resource = null)
        {
            var renamed = resource?.MovieFileIds?.Any() == true
                ? _renameService.RenameFiles(movieId, resource.MovieFileIds)
                : _renameService.RenameMovie(movieId);

            return renamed.Select(ToResource).ToList();
        }

        private static MovieFileResource ToResource(MovieFile file)
        {
            return new MovieFileResource
            {
                Id = file.Id,
                MovieId = file.MovieId,
                RelativePath = file.RelativePath,
                Path = file.Path,
                Size = file.Size,
                DateAdded = file.DateAdded,
                OriginalFilePath = file.OriginalFilePath,
                SourceTitle = file.SourceTitle,
                DownloadId = file.DownloadId,
                ReleaseGroup = file.ReleaseGroup,
                Quality = file.Quality,
                Edition = file.Edition,
                MediaInfo = file.MediaInfo.ToResource(file.SourceTitle),
                CustomFormatIds = file.CustomFormatIds
            };
        }
    }
}
