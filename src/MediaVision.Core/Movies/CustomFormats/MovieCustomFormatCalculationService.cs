using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.CustomFormats
{
    public interface IMovieCustomFormatCalculationService
    {
        List<MovieCustomFormat> ParseCustomFormat(RemoteMovie remoteMovie, long size);
        List<MovieCustomFormat> ParseCustomFormat(MovieFile movieFile, Movie movie);
    }

    public class MovieCustomFormatCalculationService : IMovieCustomFormatCalculationService
    {
        private readonly IMovieCustomFormatService _formatService;

        public MovieCustomFormatCalculationService(IMovieCustomFormatService formatService)
        {
            _formatService = formatService;
        }

        public List<MovieCustomFormat> ParseCustomFormat(RemoteMovie remoteMovie, long size)
        {
            return Parse(new CustomFormatInput
            {
                MovieInfo = remoteMovie.ParsedMovieInfo,
                Movie = remoteMovie.Movie,
                Size = size,
                Languages = remoteMovie.Languages,
                IndexerFlags = remoteMovie.Release?.IndexerFlags ?? 0
            });
        }

        public List<MovieCustomFormat> ParseCustomFormat(MovieFile movieFile, Movie movie)
        {
            return Parse(new CustomFormatInput
            {
                MovieInfo = new ParsedMovieInfo
                {
                    MovieTitle = movie.Title,
                    OriginalTitle = movie.OriginalTitle,
                    ReleaseTitle = movieFile.SourceTitle ?? Path.GetFileName(movieFile.RelativePath),
                    Quality = movieFile.Quality,
                    Edition = movieFile.Edition,
                    ReleaseGroup = movieFile.ReleaseGroup,
                    Year = movie.Year,
                    ImdbId = movie.ImdbId
                },
                Movie = movie,
                Size = movieFile.Size,
                Languages = movieFile.Languages?.Count > 0
                    ? movieFile.Languages
                    : LanguageParser.ParseLanguages(
                        movieFile.SourceTitle ?? Path.GetFileNameWithoutExtension(movieFile.RelativePath)),
                IndexerFlags = movieFile.IndexerFlags,
                Filename = Path.GetFileName(movieFile.RelativePath)
            });
        }

        private List<MovieCustomFormat> Parse(CustomFormatInput input)
        {
            var matches = new List<MovieCustomFormat>();

            foreach (var customFormat in _formatService.All())
            {
                var specificationMatches = customFormat.Specifications
                    .GroupBy(specification => specification.GetType())
                    .Select(group => new SpecificationMatchesGroup
                    {
                        Matches = group.ToDictionary(
                            specification => specification,
                            specification => specification.IsSatisfiedBy(input))
                    })
                    .ToList();

                if (specificationMatches.All(group => group.DidMatch))
                {
                    matches.Add(customFormat);
                }
            }

            return matches.OrderBy(format => format.Name).ToList();
        }
    }
}
