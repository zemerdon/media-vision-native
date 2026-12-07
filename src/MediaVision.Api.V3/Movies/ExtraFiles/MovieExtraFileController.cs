using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.ExtraFiles;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.ExtraFiles;

[V3ApiController("movie/extrafile")]
public class MovieExtraFileController : Controller
{
    private readonly IMovieExtraFileService _extraFileService;
    private readonly IMovieMetadataFileService _metadataFileService;

    public MovieExtraFileController(
        IMovieExtraFileService extraFileService,
        IMovieMetadataFileService metadataFileService)
    {
        _extraFileService = extraFileService;
        _metadataFileService = metadataFileService;
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieExtraFileResource> GetFiles(
        [FromQuery] int movieId)
    {
        if (movieId <= 0)
        {
            return new List<MovieExtraFileResource>();
        }

        var files = new List<MovieExtraFileResource>();
        files.AddRange(
            _metadataFileService.GetFilesByMovie(movieId).ToResource());
        files.AddRange(
            _extraFileService.GetFilesByMovie(movieId).ToResource());

        return files
            .OrderBy(file => file.RelativePath)
            .ThenBy(file => file.Type)
            .ToList();
    }
}
