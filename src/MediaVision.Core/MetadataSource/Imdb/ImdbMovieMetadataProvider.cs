using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MetadataSource.Tmdb;
using MediaVision.Core.Movies;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbMovieMetadataProvider : IMovieMetadataProvider
    {
        private static readonly HashSet<string> SupportedMovieTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "movie",
            "tvMovie",
            "video",
            "short",
            "tvShort",
            "tvSpecial"
        };

        private readonly IMovieImdbMetadataLookup _lookup;
        private readonly IImdbMoviePresentationEnricher _presentationEnricher;
        private readonly ITmdbMovieMetadataLookup _tmdbLookup;

        public ImdbMovieMetadataProvider(
            IMovieImdbMetadataLookup lookup,
            IImdbMoviePresentationEnricher presentationEnricher,
            ITmdbMovieMetadataLookup tmdbLookup)
        {
            _lookup = lookup;
            _presentationEnricher = presentationEnricher;
            _tmdbLookup = tmdbLookup;
        }

        public MovieMetadataSource Source => MovieMetadataSource.Imdb;

        public Movie GetMovieInfo(Movie movie)
        {
            var imdbId = Parser.Parser.NormalizeImdbId(movie.ImdbId?.Trim().ToLowerInvariant());
            if (imdbId == null)
            {
                throw new MovieNotFoundException("A valid IMDb ID is required for an IMDb-owned Movie");
            }

            ImdbTitleEntry title;
            try
            {
                title = _lookup.GetTitle(imdbId);
            }
            catch (ImdbMetadataServiceException ex)
            {
                return GetTmdbBackup(imdbId, ex);
            }

            if (title == null)
            {
                return GetTmdbBackup(imdbId);
            }

            if (!SupportedMovieTypes.Contains(title.TitleType))
            {
                throw new MovieNotFoundException($"IMDb title {imdbId} is not a supported Movie title");
            }

            var alternateTitles =
                _lookup.GetAlternateTitles(imdbId) ??
                new List<ImdbAlternateTitleEntry>();

            var mappedMovie = new Movie
            {
                ImdbId = ImdbTsvReader.FormatTconst(title.Tconst),
                MetadataSource = MovieMetadataSource.Imdb,
                Title = title.PrimaryTitle,
                OriginalTitle = title.OriginalTitle,
                Year = title.StartYear,
                Runtime = title.RuntimeMinutes,
                Genres = title.Genres ?? new List<string>(),
                AlternateTitles = alternateTitles
                    .Where(alternate => !string.IsNullOrWhiteSpace(alternate.Title))
                    .Select(alternate => new MovieAlternateTitle
                    {
                        Ordering = alternate.Ordering,
                        Title = alternate.Title,
                        Region = alternate.Region,
                        Language = alternate.Language,
                        Types = alternate.Types,
                        Attributes = alternate.Attributes,
                        IsOriginalTitle = alternate.IsOriginalTitle
                    })
                    .ToList()
            };

            var rating = _lookup.GetRating(imdbId);
            if (rating != null)
            {
                mappedMovie.ImdbRating = rating.AverageRating;
                mappedMovie.ImdbVotes = rating.NumVotes;
            }

            _presentationEnricher.Enrich(mappedMovie);
            return mappedMovie;
        }

        private Movie GetTmdbBackup(string imdbId, Exception imdbException = null)
        {
            try
            {
                var fallbackMovie = _tmdbLookup.GetByImdbId(imdbId);
                if (fallbackMovie == null ||
                    Parser.Parser.NormalizeImdbId(fallbackMovie.ImdbId) != imdbId)
                {
                    throw new MovieNotFoundException($"Movie {imdbId} was not found in IMDb or the TMDB backup");
                }

                fallbackMovie.ImdbId = imdbId;
                fallbackMovie.MetadataSource = MovieMetadataSource.Imdb;
                _presentationEnricher.Enrich(fallbackMovie);
                return fallbackMovie;
            }
            catch (TmdbMetadataServiceException ex)
            {
                throw new ImdbMetadataServiceException(
                    $"Unable to retrieve Movie metadata for {imdbId} from IMDb or the TMDB backup",
                    imdbException ?? ex);
            }
        }
    }
}
