using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Languages;
using MediaVision.Core.Movies.Importing.Manual;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("movie/manualimport")]
public class MovieManualImportController : Controller
{
    private readonly IMovieManualImportService _manualImportService;

    public MovieManualImportController(
        IMovieManualImportService manualImportService)
    {
        _manualImportService = manualImportService;
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieManualImportResource> GetMediaFiles(
        string folder,
        string downloadId,
        int? movieId,
        bool filterExistingFiles = true)
    {
        if (!movieId.HasValue &&
            folder.IsNullOrWhiteSpace() &&
            downloadId.IsNullOrWhiteSpace())
        {
            throw new BadRequestException(
                "folder, downloadId, or movieId must be provided");
        }

        var items = movieId.HasValue && downloadId.IsNullOrWhiteSpace() &&
                    folder.IsNullOrWhiteSpace()
            ? _manualImportService.GetMediaFiles(movieId.Value)
            : _manualImportService.GetMediaFiles(
                folder,
                downloadId,
                movieId,
                filterExistingFiles);

        return items.ToResource().Select(AddQualityWeight).ToList();
    }

    [HttpPost]
    [Consumes("application/json")]
    [Produces("application/json")]
    public List<MovieManualImportResource> ReprocessItems(
        [FromBody] List<MovieManualImportResource> items)
    {
        if (items == null || items.Count == 0)
        {
            throw new BadRequestException("items must be provided");
        }

        foreach (var item in items)
        {
            if (item.Movie == null || item.Movie.Id <= 0)
            {
                throw new BadRequestException(
                    "movie must be provided for every manual import item");
            }

            var processed = _manualImportService.ReprocessItem(
                item.Path,
                item.DownloadId,
                item.Movie.Id,
                item.ReleaseGroup,
                item.Quality,
                item.Languages ?? new List<Language>(),
                item.Edition,
                item.IndexerFlags);

            var mapped = AddQualityWeight(processed.ToResource());
            item.Movie = mapped.Movie;
            item.ReleaseGroup = mapped.ReleaseGroup;
            item.Quality = mapped.Quality;
            item.Languages = mapped.Languages;
            item.Edition = mapped.Edition;
            item.CustomFormats = mapped.CustomFormats;
            item.CustomFormatScore = mapped.CustomFormatScore;
            item.IndexerFlags = mapped.IndexerFlags;
            item.Rejections = mapped.Rejections;
            item.QualityWeight = mapped.QualityWeight;
        }

        return items;
    }

    private static MovieManualImportResource AddQualityWeight(
        MovieManualImportResource item)
    {
        if (item.Quality?.Quality != null)
        {
            var definition = MediaVision.Core.Movies.Qualities.MovieQualityCatalog.DefaultQualityDefinitions
                .Single(q => q.Quality == item.Quality.Quality);
            item.QualityWeight = definition.Weight;
            item.QualityWeight += item.Quality.Revision.Real * 10;
            item.QualityWeight += item.Quality.Revision.Version;
        }

        return item;
    }
}
