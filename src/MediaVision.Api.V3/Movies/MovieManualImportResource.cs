using System.Collections.Generic;
using System.Linq;
using MediaVision.Api.V3.CustomFormats;
using MediaVision.Common.Crypto;
using MediaVision.Core.Languages;
using MediaVision.Core.Movies.Importing;
using MediaVision.Core.Movies.Importing.Manual;
using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies;

public class MovieManualImportResource : RestResource
{
    public string Path { get; set; }
    public string RelativePath { get; set; }
    public string FolderName { get; set; }
    public string Name { get; set; }
    public long Size { get; set; }
    public MovieResource Movie { get; set; }
    public int? MovieFileId { get; set; }
    public string ReleaseGroup { get; set; }
    public QualityModel Quality { get; set; }
    public List<Language> Languages { get; set; }
    public string Edition { get; set; }
    public int QualityWeight { get; set; }
    public string DownloadId { get; set; }
    public List<CustomFormatResource> CustomFormats { get; set; }
    public int CustomFormatScore { get; set; }
    public int IndexerFlags { get; set; }
    public List<MovieManualImportRejectionResource> Rejections { get; set; }
}

public class MovieManualImportRejectionResource
{
    public MovieImportRejectionReason Reason { get; set; }
    public string Message { get; set; }
}

public static class MovieManualImportResourceMapper
{
    public static MovieManualImportResource ToResource(
        this MovieManualImportItem model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieManualImportResource
        {
            Id = HashConverter.GetHashInt31(model.Path),
            Path = model.Path,
            RelativePath = model.RelativePath,
            FolderName = model.FolderName,
            Name = model.Name,
            Size = model.Size,
            Movie = model.Movie.ToResource(),
            MovieFileId = model.MovieFileId,
            ReleaseGroup = model.ReleaseGroup,
            Quality = model.Quality,
            Languages = model.Languages,
            Edition = model.Edition,
            DownloadId = model.DownloadId,
            CustomFormats = model.CustomFormats.ToResource(false),
            CustomFormatScore = model.CustomFormatScore,
            IndexerFlags = model.IndexerFlags,
            Rejections = model.Decision.Accepted
                ? []
                :
                [
                    new MovieManualImportRejectionResource
                    {
                        Reason = model.Decision.Reason,
                        Message = model.Decision.Message
                    }
                ]
        };
    }

    public static List<MovieManualImportResource> ToResource(
        this IEnumerable<MovieManualImportItem> models)
    {
        return models.Select(ToResource).ToList();
    }
}
