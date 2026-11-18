using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Crypto;
using MediaVision.Core.Download;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Blocklisting;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/queue")]
    public class MovieQueueController : Controller
    {
        private readonly IMovieTrackedDownloadService _movieTrackedDownloadService;
        private readonly IMovieProvideDownloadClient _movieDownloadClientProvider;
        private readonly IMovieFailedDownloadService _movieFailedDownloadService;
        private readonly IMoviePendingReleaseService _moviePendingReleaseService;
        private readonly IMovieBlocklistService _movieBlocklistService;
        private readonly IMovieService _movieService;

        public MovieQueueController(
            IMovieTrackedDownloadService movieTrackedDownloadService,
            IMovieProvideDownloadClient movieDownloadClientProvider,
            IMovieFailedDownloadService movieFailedDownloadService,
            IMoviePendingReleaseService moviePendingReleaseService,
            IMovieBlocklistService movieBlocklistService,
            IMovieService movieService)
        {
            _movieTrackedDownloadService = movieTrackedDownloadService;
            _movieDownloadClientProvider = movieDownloadClientProvider;
            _movieFailedDownloadService = movieFailedDownloadService;
            _moviePendingReleaseService = moviePendingReleaseService;
            _movieBlocklistService = movieBlocklistService;
            _movieService = movieService;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieQueueResource> GetQueue()
        {
            var tracked = _movieTrackedDownloadService.GetTrackedDownloads()
                .Where(item => item.IsTrackable)
                .Select(ToResource)
                .ToList();

            // Negative IDs reserve a collision-free queue namespace for Movie
            // pending rows, distinct from positive hashed client download IDs.
            var pending = (_moviePendingReleaseService.All() ?? new List<MoviePendingRelease>())
                .Where(item => item.Id > 0 && item.MovieId > 0 && item.Release != null)
                .ToList();

            if (pending.Count != 0)
            {
                var movies = _movieService.GetAllMovies()
                    .ToDictionary(movie => movie.Id);

                foreach (var item in pending)
                {
                    if (movies.TryGetValue(item.MovieId, out var movie))
                    {
                        tracked.Add(ToPendingResource(item, movie));
                    }
                }
            }

            return tracked.OrderBy(item => item.IsPending ? 0 : 1)
                .ThenBy(item => item.TimeLeft)
                .ToList();
        }

        [HttpDelete("{id:int}")]
        public void RemoveQueueItem(
            int id,
            bool removeFromClient = true,
            bool blocklist = false,
            bool skipRedownload = false,
            bool changeCategory = false)
        {
            if (id < 0 && id != int.MinValue)
            {
                var pending = _moviePendingReleaseService.All()
                    .FirstOrDefault(item => item.Id == -id && item.MovieId > 0 && item.Release != null);

                if (pending == null)
                {
                    throw new NotFoundException();
                }

                if (changeCategory)
                {
                    throw new BadRequestException();
                }

                if (blocklist)
                {
                    _movieBlocklistService.BlockPendingRelease(pending);
                }

                _moviePendingReleaseService.Delete(pending.Id);
                return;
            }

            var trackedDownload = GetTrackedDownload(id);

            if (trackedDownload == null)
            {
                throw new NotFoundException();
            }

            var downloadClient = _movieDownloadClientProvider.Get(trackedDownload.DownloadClient);

            if (downloadClient == null)
            {
                throw new BadRequestException();
            }

            if (removeFromClient)
            {
                downloadClient.RemoveItem(trackedDownload.DownloadItem, true);
            }
            else if (changeCategory)
            {
                downloadClient.MarkMovieItemAsImported(trackedDownload.DownloadItem);
            }

            if (blocklist)
            {
                _movieFailedDownloadService.MarkAsFailed(
                    trackedDownload,
                    "Manually removed from Movie queue",
                    null,
                    skipRedownload);
            }

            _movieTrackedDownloadService.StopTracking(trackedDownload.DownloadClient, trackedDownload.DownloadItem.DownloadId);
        }

        private static MovieQueueResource ToPendingResource(
            MoviePendingRelease pending,
            Movie movie)
        {
            var release = pending.Release;
            return new MovieQueueResource
            {
                Id = -pending.Id,
                IsPending = true,
                PendingReason = pending.Reason,
                MovieId = movie.Id,
                MovieTitle = movie.Title,
                MovieYear = movie.Year,
                ImdbId = movie.ImdbId,
                Title = release.Title,
                Protocol = release.DownloadProtocol,
                Indexer = release.Indexer,
                Status = DownloadItemStatus.Queued,
                Size = release.Size,
                SizeLeft = release.Size,
                Added = pending.Added
            };
        }

        private MovieTrackedDownload GetTrackedDownload(int id)
        {
            return _movieTrackedDownloadService.GetTrackedDownloads()
                .FirstOrDefault(item =>
                    item.IsTrackable &&
                    HashConverter.GetHashInt31(
                        $"movieTrackedDownload-{item.DownloadClient}-{item.DownloadItem.DownloadId}") == id);
        }

        private static MovieQueueResource ToResource(MovieTrackedDownload trackedDownload)
        {
            var movie = trackedDownload.RemoteMovie?.Movie;
            var item = trackedDownload.DownloadItem;

            return new MovieQueueResource
            {
                Id = HashConverter.GetHashInt31($"movieTrackedDownload-{trackedDownload.DownloadClient}-{item.DownloadId}"),
                MovieId = movie?.Id ?? 0,
                MovieTitle = movie?.Title,
                MovieYear = movie?.Year ?? 0,
                ImdbId = movie?.ImdbId,
                Title = item.Title,
                DownloadId = item.DownloadId,
                Category = item.Category,
                Protocol = trackedDownload.Protocol,
                DownloadClient = item.DownloadClientInfo?.Name,
                DownloadClientHasPostImportCategory =
                    item.DownloadClientInfo?.HasPostImportCategory ?? false,
                Indexer = trackedDownload.Indexer,
                Status = item.Status,
                TrackedDownloadStatus = trackedDownload.Status,
                State = trackedDownload.State,
                StatusMessages = trackedDownload.StatusMessages.ToList(),
                Size = item.TotalSize,
                SizeLeft = item.RemainingSize,
                TimeLeft = item.RemainingTime,
                OutputPath = item.OutputPath.ToString(),
                Added = trackedDownload.Added
            };
        }
    }
}
