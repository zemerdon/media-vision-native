using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Core.Movies.ExtraFiles;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.ExtraFiles;

public enum MovieExtraFileType
{
    Other,
    Metadata,
    Subtitle
}

public class MovieExtraFileResource : RestResource
{
    public int MovieId { get; set; }
    public int MovieFileId { get; set; }
    public string RelativePath { get; set; }
    public string Extension { get; set; }
    public global::System.DateTime Added { get; set; }
    public global::System.DateTime LastUpdated { get; set; }
    public MovieExtraFileType Type { get; set; }
}

public static class MovieExtraFileResourceMapper
{
    // Movie extras are independently persisted; recognized subtitle sidecars
    // need no Series-owned subtitle service or shared operational state.
    private static readonly HashSet<string> SubtitleExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".srt", ".ass", ".ssa", ".sub", ".vtt",
            ".sup", ".idx", ".smi", ".ttml", ".dfxp"
        };

    public static MovieExtraFileResource ToResource(
        this MovieExtraFile model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieExtraFileResource
        {
            Id = model.Id,
            MovieId = model.MovieId,
            MovieFileId = model.MovieFileId,
            RelativePath = model.RelativePath,
            Extension = model.Extension,
            Added = model.Added,
            LastUpdated = model.LastUpdated,
            Type = SubtitleExtensions.Contains(Path.GetExtension(model.RelativePath ?? string.Empty))
                ? MovieExtraFileType.Subtitle
                : MovieExtraFileType.Other
        };
    }

    public static MovieExtraFileResource ToResource(
        this MovieMetadataFile model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieExtraFileResource
        {
            Id = model.Id,
            MovieId = model.MovieId,
            MovieFileId = model.MovieFileId,
            RelativePath = model.RelativePath,
            Extension = model.Extension,
            Added = model.Added,
            LastUpdated = model.LastUpdated,
            Type = MovieExtraFileType.Metadata
        };
    }

    public static List<MovieExtraFileResource> ToResource(
        this IEnumerable<MovieExtraFile> models)
    {
        return models.Select(ToResource).ToList();
    }

    public static List<MovieExtraFileResource> ToResource(
        this IEnumerable<MovieMetadataFile> models)
    {
        return models.Select(ToResource).ToList();
    }
}
