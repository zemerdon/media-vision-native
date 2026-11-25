using System;
using System.Collections.Generic;
using FluentValidation;
using FluentValidation.Results;
using MediaVision.Common.EnsureThat;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.Credits;
using MediaVision.Core.Movies.Events;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IAddMovieService
    {
        Movie AddMovie(Movie newMovie);
    }

    public class AddMovieService : IAddMovieService
    {
        private readonly IMovieService _movieService;
        private readonly IMovieMetadataProviderFactory _metadataProviderFactory;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IMovieCollectionLinkService _collectionLinkService;
        private readonly IMovieCreditService _movieCreditService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public AddMovieService(IMovieService movieService,
                               IMovieMetadataProviderFactory metadataProviderFactory,
                               IMoviePathBuilder moviePathBuilder,
                               IMovieQualityProfileService qualityProfileService,
                               IMovieCollectionLinkService collectionLinkService,
                               IMovieCreditService movieCreditService,
                               IEventAggregator eventAggregator,
                               Logger logger)
        {
            _movieService = movieService;
            _metadataProviderFactory = metadataProviderFactory;
            _moviePathBuilder = moviePathBuilder;
            _qualityProfileService = qualityProfileService;
            _collectionLinkService = collectionLinkService;
            _movieCreditService = movieCreditService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public Movie AddMovie(Movie newMovie)
        {
            Ensure.That(newMovie, () => newMovie).IsNotNull();

            NormalizeIdentity(newMovie);

            if (newMovie.TmdbId > 0 &&
                _movieService.FindByTmdbId(newMovie.TmdbId) != null)
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new ValidationFailure(
                        "TmdbId",
                        "A Movie with this TMDb ID has already been added",
                        newMovie.TmdbId)
                });
            }

            if (newMovie.ImdbId != null &&
                _movieService.FindByImdbId(newMovie.ImdbId) != null)
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new ValidationFailure(
                        "ImdbId",
                        "A Movie with this IMDb ID has already been added",
                        newMovie.ImdbId)
                });
            }

            var providerMovie = _metadataProviderFactory.GetProvider(newMovie).GetMovieInfo(newMovie);
            providerMovie.ApplyLocalSettings(newMovie);
            providerMovie.MetadataSource = newMovie.MetadataSource;
            providerMovie.TmdbId = newMovie.TmdbId > 0 ? newMovie.TmdbId : providerMovie.TmdbId;
            providerMovie.ImdbId ??= newMovie.ImdbId;
            providerMovie.CleanTitle = providerMovie.Title.CleanMovieTitle();
            providerMovie.SortTitle = providerMovie.Title;
            providerMovie.UpdateStatus();
            providerMovie.Added = DateTime.UtcNow;
            providerMovie.LastInfoSync = DateTime.UtcNow;

            if (providerMovie.QualityProfileId <= 0)
            {
                providerMovie.QualityProfileId = _qualityProfileService.GetDefault().Id;
            }

            if (string.IsNullOrWhiteSpace(providerMovie.Path) && providerMovie.RootFolderId > 0)
            {
                providerMovie.Path = _moviePathBuilder.BuildPath(providerMovie);
            }

            _collectionLinkService.Apply(providerMovie);

            _logger.Info("Adding Movie {0} Path: [{1}]", providerMovie, providerMovie.Path);
            var added = _movieService.AddMovie(providerMovie);
            _movieCreditService.Refresh(added);
            _eventAggregator.PublishEvent(new MovieAddedEvent(added));
            return added;
        }

        private static void NormalizeIdentity(Movie movie)
        {
            if (movie.MetadataSource == MovieMetadataSource.Tmdb)
            {
                if (movie.TmdbId <= 0)
                {
                    throw new ValidationException(new List<ValidationFailure>
                    {
                        new ValidationFailure(
                            "TmdbId",
                            "TMDb-owned Movies require a positive TMDb ID",
                            movie.TmdbId)
                    });
                }

                // IMDb is optional for TMDb. A malformed secondary ID
                // cannot override a trusted primary provider identity.
                movie.ImdbId = Parser.Parser.NormalizeImdbId(
                    movie.ImdbId?.Trim().ToLowerInvariant());
                return;
            }

            if (movie.MetadataSource != MovieMetadataSource.Imdb)
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new ValidationFailure(
                        "MetadataSource",
                        $"Unknown Movie metadata source {movie.MetadataSource}",
                        movie.MetadataSource)
                });
            }

            var normalized = Parser.Parser.NormalizeImdbId(movie.ImdbId?.Trim().ToLowerInvariant());
            if (normalized == null)
            {
                throw new ValidationException(new List<ValidationFailure>
                {
                    new ValidationFailure("ImdbId", "A valid IMDb ID is required", movie.ImdbId)
                });
            }

            movie.ImdbId = normalized;
        }
    }
}
