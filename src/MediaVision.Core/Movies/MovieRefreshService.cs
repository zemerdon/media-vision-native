using System;
using System.Threading.Tasks;
using MediaVision.Core.Configuration;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.Credits;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IMovieRefreshService
    {
        Movie RefreshMovie(int movieId);
    }

    public class MovieRefreshService : IMovieRefreshService
    {
        private readonly IMovieService _movieService;
        private readonly IMovieMetadataProviderFactory _metadataProviderFactory;
        private readonly IMovieDiskScanService _movieDiskScanService;
        private readonly IMovieMediaManagementConfigService _mediaManagementConfigService;
        private readonly IMovieCollectionLinkService _collectionLinkService;
        private readonly IMovieCreditService _movieCreditService;
        private readonly IMvArtworkClient _artwork;
        private readonly Logger _logger;

        public MovieRefreshService(IMovieService movieService,
                                   IMovieMetadataProviderFactory metadataProviderFactory,
                                   IMovieDiskScanService movieDiskScanService,
                                   IMovieMediaManagementConfigService mediaManagementConfigService,
                                   IMovieCollectionLinkService collectionLinkService,
                                   IMovieCreditService movieCreditService,
                                   IMvArtworkClient artwork,
                                   Logger logger)
        {
            _movieService = movieService;
            _metadataProviderFactory = metadataProviderFactory;
            _movieDiskScanService = movieDiskScanService;
            _mediaManagementConfigService = mediaManagementConfigService;
            _collectionLinkService = collectionLinkService;
            _movieCreditService = movieCreditService;
            _artwork = artwork;
            _logger = logger;
        }

        public Movie RefreshMovie(int movieId)
        {
            lock (MovieFolderPathGate.Sync)
            {
                return RefreshCurrentMovie(movieId);
            }
        }

        private Movie RefreshCurrentMovie(int movieId)
        {
            var existing = _movieService.GetMovie(movieId);
            Movie result;

            try
            {
                var refreshed = _metadataProviderFactory.GetProvider(existing).GetMovieInfo(existing);
                refreshed.Id = existing.Id;
                refreshed.TmdbId = existing.TmdbId > 0 ? existing.TmdbId : refreshed.TmdbId;

                if (string.IsNullOrWhiteSpace(refreshed.Overview))
                {
                    refreshed.Overview = existing.Overview;
                }

                if (refreshed.Images == null || refreshed.Images.Count == 0)
                {
                    refreshed.Images = existing.Images;
                }

                if (refreshed.AlternateTitles == null ||
                    refreshed.AlternateTitles.Count == 0)
                {
                    refreshed.AlternateTitles = existing.AlternateTitles;
                }

                // IMDb ratings are optional enrichment: preserve known values when the
                // private metadata API has no rating or is temporarily unavailable.
                refreshed.ImdbRating ??= existing.ImdbRating;
                refreshed.ImdbVotes ??= existing.ImdbVotes;

                // Optional Movie enrichment must not erase previously known values.
                if (string.IsNullOrWhiteSpace(refreshed.Studio))
                {
                    refreshed.Studio = existing.Studio;
                }

                if (string.IsNullOrWhiteSpace(refreshed.OriginalLanguage))
                {
                    refreshed.OriginalLanguage = existing.OriginalLanguage;
                }

                if (refreshed.Keywords == null || refreshed.Keywords.Count == 0)
                {
                    refreshed.Keywords = existing.Keywords ?? new System.Collections.Generic.List<string>();
                }

                if (refreshed.Certification == null)
                {
                    refreshed.Certification = existing.Certification;
                }

                if (refreshed.CollectionTitle == null &&
                    refreshed.CollectionTmdbId == 0)
                {
                    refreshed.CollectionTitle = existing.CollectionTitle;
                    refreshed.CollectionTmdbId = existing.CollectionTmdbId;
                }

                refreshed.InCinemas ??= existing.InCinemas;
                refreshed.PhysicalRelease ??= existing.PhysicalRelease;
                refreshed.DigitalRelease ??= existing.DigitalRelease;
                refreshed.UpdateStatus();

                refreshed.ApplyLocalSettings(existing);
                refreshed.CleanTitle = refreshed.Title.CleanMovieTitle();
                refreshed.SortTitle = refreshed.Title;
                refreshed.Added = existing.Added;
                refreshed.LastInfoSync = DateTime.UtcNow;
                _collectionLinkService.Apply(refreshed);

                result = _movieService.UpdateMovie(refreshed);
                _movieCreditService.Refresh(result);
            }
            catch (MovieNotFoundException ex) when (
                ex.Message.StartsWith("IMDb title ", StringComparison.Ordinal) &&
                ex.Message.EndsWith(" is not a supported Movie title", StringComparison.Ordinal))
            {
                // Older imported Radarr libraries may contain television entries
                // stored as Movies. Never change their identity or files to
                // force a modern IMDb movie-only metadata refresh.
                _logger.Debug("Skipping unsupported legacy IMDb title for Movie {0}; preserving existing local state", existing);
                result = existing;
            }
            catch (MovieMetadataProviderNotFoundException)
            {
                // Old TMDb-owned records remain readable even if that optional
                // metadata provider is no longer registered. Do not treat a
                // predictable legacy-source mismatch as a new outage.
                _logger.Debug("Skipping unavailable legacy metadata source for Movie {0}; preserving existing local state", existing);
                result = existing;
            }
            catch (Exception ex) when (ex is MovieNotFoundException ||
                                       ex is ImdbMetadataServiceException)
            {
                _logger.Error(ex, "Could not refresh Movie {0}; preserving existing local state", existing);
                throw;
            }

            if ((_mediaManagementConfigService.GetConfig() ?? MovieMediaManagementConfig.Default).RescanAfterRefresh !=
                RescanAfterRefreshType.Never)
            {
                try
                {
                    _movieDiskScanService.Scan(result);
                }
                catch (Exception ex)
                {
                    _logger.Error(
                        ex,
                        "Could not rescan Movie {0} after refresh; preserving existing MovieFile state",
                        result);
                }
            }
            else
            {
                _logger.Debug(
                    "Movie rescan after refresh is disabled; preserving current MovieFile state for {0}",
                    result);
            }

            if (_artwork.MoviesSelected)
            {
                var refreshedMovie = result;
                _ = Task.Run(() => _artwork.RegisterMovie(refreshedMovie));
            }

            return result;
        }
    }
}
