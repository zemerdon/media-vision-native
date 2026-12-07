using System;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/import")]
    public class MovieImportController : Controller
    {
        private readonly IAddMovieService _addMovieService;
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMovieDiskScanService _diskScanService;

        public MovieImportController(
            IAddMovieService addMovieService,
            IMovieRootFolderService rootFolderService,
            IMovieDiskScanService diskScanService)
        {
            _addMovieService = addMovieService;
            _rootFolderService = rootFolderService;
            _diskScanService = diskScanService;
        }

        [HttpPost]
        [Produces("application/json")]
        public MovieResource Import([FromBody] MovieResource resource)
        {
            if (resource.RootFolderId <= 0)
            {
                throw new InvalidOperationException("Movie root folder is required for library import");
            }

            if (resource.Path.IsNullOrWhiteSpace())
            {
                throw new InvalidOperationException("Existing Movie folder path is required for library import");
            }

            var root = _rootFolderService.Get(resource.RootFolderId);

            if (!root.Path.IsParentPath(resource.Path))
            {
                throw new InvalidOperationException(
                    $"Movie library import path '{resource.Path}' is outside Movie root '{root.Path}'");
            }

            resource.RootFolderPath = root.Path;
            var movie = _addMovieService.AddMovie(resource.ToModel());
            _diskScanService.Scan(movie);

            var result = movie.ToResource();
            result.RootFolderPath = root.Path;
            return result;
        }
    }
}
