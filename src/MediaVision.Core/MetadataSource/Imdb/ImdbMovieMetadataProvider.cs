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
        private readonly ITmdbMovieMetadataLookup _tmdbArtworkLookup;
        private readonly IMovieMetadataPreferencesService _moviePreferences;

        public ImdbMovieMetadataProvider(
            IMovieImdbMetadataLookup lookup,
            ITmdbMovieMetadataLookup tmdbArtworkLookup,
            IMovieMetadataPreferencesService moviePreferences)
        {
            _lookup = lookup;
            _tmdbArtworkLookup = tmdbArtworkLookup;
            _moviePreferences = moviePreferences;
        }

        public MovieMetadataSource Source => MovieMetadataSource.Imdb;

        public Movie GetMovieInfo(Movie movie)
        {
            var imdbId = Parser.Parser.NormalizeImdbId(movie.ImdbId?.Trim().ToLowerInvariant());
            if (imdbId == null)
            {
                throw new MovieNotFoundException("A valid IMDb ID is required for an IMDb-owned Movie");
            }

            // IMDb owns all metadata on this path. A private IMDb API
            // outage does not authorize switching data ownership to TMDb
            // under an IMDb label. Existing Movie records are preserved by
            // the refresh service and may be retried after recovery.
            var title = _lookup.GetTitle(imdbId);
            if (title == null)
            {
                throw new MovieNotFoundException($"IMDb Movie {imdbId} was not found");
            }

            var settings = _moviePreferences.Get() ?? new MovieMetadataPreferences();
            var featureEpisode = false;
            if (!SupportedMovieTypes.Contains(title.TitleType))
            {
                // An episode is eligible here only if the independently
                // enabled Movie provider confirms the exact standalone feature.
                // A client-supplied TMDb ID alone is not sufficient.
                if (title.TitleType != "tvEpisode" || !settings.TmdbEnabled || movie.TmdbId <= 0 ||
                    ImdbTsvReader.FormatTconst(title.Tconst) != imdbId)
                {
                    throw new MovieNotFoundException($"IMDb title {imdbId} is not a supported Movie title");
                }

                var linked = _tmdbArtworkLookup.GetUniqueImportIdentityByImdbId(imdbId);
                var detail = _tmdbArtworkLookup.GetByTmdbId(movie.TmdbId);
                if (linked?.TmdbId != movie.TmdbId || detail?.TmdbId != movie.TmdbId ||
                    !MovieImportDecisionEngine.CorroboratesFeatureEpisode(linked, title) ||
                    !MovieImportDecisionEngine.CorroboratesFeatureEpisode(detail, title))
                {
                    throw new MovieNotFoundException($"IMDb episode {imdbId} is not a corroborated standalone feature");
                }

                featureEpisode = true;
            }

            var alternateTitles =
                _lookup.GetAlternateTitles(imdbId) ??
                new List<ImdbAlternateTitleEntry>();

            var mappedMovie = new Movie
            {
                ImdbId = ImdbTsvReader.FormatTconst(title.Tconst),
                MetadataSource = MovieMetadataSource.Imdb,
                TmdbId = featureEpisode ? movie.TmdbId : 0,
                Title = !string.IsNullOrWhiteSpace(title.PrimaryTitle)
                    ? title.PrimaryTitle : title.OriginalTitle,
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

            // IMDb owns the metadata. MVArtwork is separately supplied by
            // the authenticated MV API artwork pipeline. If the operator has
            // selected native TMDb artwork instead, borrow ONLY artwork
            // from a canonical IMDb-ID match, never any TMDb metadata.
            // IMDb owns all Movie metadata. Selecting TMDb as the *artwork*
            // provider is independent of the Movie metadata provider toggle.
            // A previously verified TMDb identity is authoritative for the
            // secondary link but must be checked against IMDb on every fetch.
            if (settings.ArtworkSource == "tmdb")
            {
                try
                {
                    var linkedTmdbId = movie.TmdbId;
                    var artwork = linkedTmdbId > 0
                        ? _tmdbArtworkLookup.GetByTmdbId(linkedTmdbId)
                        : _tmdbArtworkLookup.GetByImdbId(imdbId);

                    if (artwork != null &&
                        artwork.TmdbId > 0 &&
                        (linkedTmdbId <= 0 || artwork.TmdbId == linkedTmdbId) &&
                        Parser.Parser.NormalizeImdbId(artwork.ImdbId) == imdbId)
                    {
                        mappedMovie.TmdbId = artwork.TmdbId;
                        mappedMovie.Images = artwork.Images;
                    }
                }
                catch (TmdbMetadataServiceException)
                {
                    // Optional artwork cannot make IMDb metadata unavailable
                    // or erase an existing, identity-verified TMDb link.
                }
            }

            return mappedMovie;
        }
    }
}
