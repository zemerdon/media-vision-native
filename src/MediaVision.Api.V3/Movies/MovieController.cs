using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaVision.Common.Cache;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Exceptions;
using MediaVision.Core.IndexerSearch;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Parser.Model;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;
using HttpStatusCode = System.Net.HttpStatusCode;

namespace MediaVision.Api.V3.Movies
{
    public class MovieFixMatchRequest
    {
        public string ExpectedImdbId { get; set; }
        public string VerifiedImdbId { get; set; }
        public bool Confirm { get; set; }
    }

    [V3ApiController]
    public class MovieController : RestController<MovieResource>
    {
        private readonly IMovieService _movieService;
        private readonly IMovieIdentityFixService _identityFix;
        private readonly IAddMovieService _addMovieService;
        private readonly IMovieRefreshService _movieRefreshService;
        private readonly IMovieReleaseSearchService _movieReleaseSearchService;
        private readonly IMovieDownloadService _movieDownloadService;
        private readonly IMovieRootFolderService _movieRootFolderService;
        private readonly IMoviePathBuilder _moviePathBuilder;
        private readonly IMovieQualityProfileService _movieQualityProfileService;
        private readonly IMovieMetadataSearchService _movieMetadataSearchService;
        private readonly IMovieDiskScanService _movieDiskScanService;
        private readonly IMovieDeletionService _movieDeletionService;
        private readonly IMovieFileService _movieFileService;
        private readonly IMvArtworkClient _mvArtwork;
        private readonly ICached<RemoteMovie> _remoteMovieCache;

        public MovieController(IMovieService movieService,
                               IMovieIdentityFixService identityFix,
                               IAddMovieService addMovieService,
                               IMovieRefreshService movieRefreshService,
                               IMovieReleaseSearchService movieReleaseSearchService,
                               IMovieDownloadService movieDownloadService,
                               IMovieRootFolderService movieRootFolderService,
                               IMoviePathBuilder moviePathBuilder,
                               IMovieQualityProfileService movieQualityProfileService,
                               IMovieMetadataSearchService movieMetadataSearchService,
                               IMovieDiskScanService movieDiskScanService,
                               IMovieDeletionService movieDeletionService,
                               IMovieFileService movieFileService,
                               IMvArtworkClient mvArtwork,
                               ICacheManager cacheManager)
        {
            _movieService = movieService;
            _identityFix = identityFix;
            _addMovieService = addMovieService;
            _movieRefreshService = movieRefreshService;
            _movieReleaseSearchService = movieReleaseSearchService;
            _movieDownloadService = movieDownloadService;
            _movieRootFolderService = movieRootFolderService;
            _moviePathBuilder = moviePathBuilder;
            _movieQualityProfileService = movieQualityProfileService;
            _movieMetadataSearchService = movieMetadataSearchService;
            _movieDiskScanService = movieDiskScanService;
            _movieDeletionService = movieDeletionService;
            _movieFileService = movieFileService;
            _mvArtwork = mvArtwork;
            _remoteMovieCache = cacheManager.GetCache<RemoteMovie>(
                GetType(),
                "movieInteractiveReleases");
        }

        protected override MovieResource GetResourceById(int id)
        {
            return ToResource(_movieService.GetMovie(id));
        }

        // Only requested when the independent manager's No Posters filter
        // is selected. Never make artwork catalogue calls during normal list
        // loading or borrow the other manager's MV API configuration.
        [HttpGet("artwork/cached")]
        public object CachedMoviePosters()
        {
            var cached = _mvArtwork.CachedPosterIds("movie");
            return new { available = cached != null, cachedIds = cached ?? Array.Empty<int>() };
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieResource> GetMovies()
        {
            var fileStats = _movieFileService.GetAllFiles()
                .GroupBy(file => file.MovieId)
                .ToDictionary(
                    group => group.Key,
                    group => new
                    {
                        Count = group.Count(),
                        Size = group.Sum(file => file.Size)
                    });

            var movies = _movieService.GetAllMovies();

            // The full-details Movie root-folder getter checks mount space,
            // walks unmapped directories and may inspect movie filenames.
            // A library index needs persisted root paths only: read them once
            // from the independent Movies repository, with NO filesystem I/O.
            var rootFolderPaths = movies.Any(movie => movie.RootFolderId > 0)
                ? _movieRootFolderService.GetPaths() ?? new Dictionary<int, string>()
                : new Dictionary<int, string>();

            return movies
                .Select(movie =>
                {
                    if (fileStats.TryGetValue(movie.Id, out var stats))
                    {
                        return ToResource(movie, stats.Count, stats.Size, rootFolderPaths);
                    }

                    return ToResource(movie, 0, 0, rootFolderPaths);
                })
                .ToList();
        }

        [RestPostById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<MovieResource> AddMovie([FromBody] MovieResource resource)
        {
            var movie = _addMovieService.AddMovie(resource.ToModel());
            return Created(movie.Id);
        }

        [RestDeleteById]
        public IActionResult DeleteMovie(int id, bool deleteFiles = false)
        {
            _movieDeletionService.DeleteMovie(id, deleteFiles);
            return NoContent();
        }

        [HttpGet("lookup/title")]
        [Produces("application/json")]
        public List<MovieResource> LookupMovieByTitle(
            string term,
            int? year = null,
            int limit = 20,
            bool independentVerification = false,
            bool importMode = false)
        {
            return (independentVerification
                ? _movieMetadataSearchService.SearchIndependent(term, year, limit)
                : importMode
                    ? _movieMetadataSearchService.SearchForImport(term, year, limit)
                    : _movieMetadataSearchService.Search(term, year, limit))
                .Select(movie => movie.ToResource())
                .ToList();
        }

        [HttpGet("lookup/importDecision")]
        [Produces("application/json")]
        public IActionResult DecideMovieImport(string term, int? year = null, bool includeShortFilms = true, CancellationToken cancellationToken = default)
        {
            var decision = _movieMetadataSearchService.DecideImport(term, year, includeShortFilms, cancellationToken);
            return Ok(new
            {
                decision.Status,
                decision.Reason,
                decision.ReviewEvidence,
                decision.SecondaryRuntimeMinutes,
                decision.TmdbEvidenceRequests,
                decision.LookupDurationMs,
                Candidates = decision.Candidates.Select(movie => movie.ToResource()).ToList(),
                Selected = decision.Selected?.ToResource(),
                Suggested = decision.Suggested?.ToResource(),
                SelectionPreview = decision.SelectionPreview?.ToResource()
            });
        }

        [HttpGet("lookup/importDiscovery")]
        [Produces("application/json")]
        public IActionResult DiscoverMovieImport(string term, int? year = null, CancellationToken cancellationToken = default)
        {
            var result = _movieMetadataSearchService.DiscoverImport(term, year, cancellationToken);
            return Ok(new
            {
                result.Status,
                result.Requests,
                result.PlannedQueries,
                result.CompletedQueries,
                result.Evidence,
                Pages = result.Pages.Select(page => new
                {
                    page.Term,
                    page.Year,
                    page.Capped,
                    Candidates = page.Candidates?.Select(movie => movie?.ToResource()).ToList()
                }).ToList(),
                Corroborated = result.Corroborated.Select(movie => movie.ToResource()).ToList()
            });
        }

        [HttpPost("{id:int}/fix-match")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public MovieResource FixMovieMatch(int id, [FromBody] MovieFixMatchRequest request)
        {
            if (request == null || !request.Confirm)
            {
                throw new InvalidOperationException(
                    "Select and apply a verified IMDb Movie identity.");
            }

            return ToResource(_identityFix.Fix(
                id, request.ExpectedImdbId, request.VerifiedImdbId));
        }

        [HttpPost("{id:int}/rescan")]
        [Produces("application/json")]
        public MovieResource RescanMovie(int id)
        {
            var movie = _movieService.GetMovie(id);
            _movieDiskScanService.Scan(movie);
            return ToResource(movie);
        }

        [HttpPost("{id:int}/refresh")]
        [Produces("application/json")]
        public MovieResource RefreshMovie(int id)
        {
            return ToResource(_movieRefreshService.RefreshMovie(id));
        }

        [HttpPost("{id:int}/rootfolder/{rootFolderId:int}")]
        [Produces("application/json")]
        public MovieResource AssignRootFolder(int id, int rootFolderId)
        {
            var movie = _movieService.GetMovie(id);
            var rootFolder = _movieRootFolderService.Get(rootFolderId);

            if (movie.Path.IsNotNullOrWhiteSpace() &&
                !rootFolder.Path.IsParentPath(movie.Path) &&
                !rootFolder.Path.PathEquals(movie.Path))
            {
                throw new InvalidOperationException("Existing Movie path is outside the requested Movie root folder; moving existing Movie files is not part of this operation");
            }

            movie.RootFolderId = rootFolder.Id;
            movie.RootFolderPath = rootFolder.Path;

            if (movie.Path.IsNullOrWhiteSpace())
            {
                movie.Path = _moviePathBuilder.BuildPath(movie);
            }

            _movieService.UpdateMovie(movie);
            return ToResource(movie);
        }

        [HttpPost("{id:int}/qualityprofile/{qualityProfileId:int}")]
        [Produces("application/json")]
        public MovieResource AssignQualityProfile(int id, int qualityProfileId)
        {
            var movie = _movieService.GetMovie(id);
            var profile = _movieQualityProfileService.Get(qualityProfileId);

            movie.QualityProfileId = profile.Id;
            _movieService.UpdateMovie(movie);

            return ToResource(movie);
        }

        [HttpPut("{id:int}/monitored")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public MovieResource UpdateMonitored(int id, [FromBody] MovieMonitoredResource resource)
        {
            var movie = _movieService.GetMovie(id);
            movie.Monitored = resource.Monitored;
            _movieService.UpdateMovie(movie);
            return ToResource(movie);
        }

        [HttpPut("{id:int}/tags")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public MovieResource UpdateTags(int id, [FromBody] HashSet<int> tags)
        {
            var movie = _movieService.GetMovie(id);
            movie.Tags = tags ?? new HashSet<int>();
            _movieService.UpdateMovie(movie);
            return ToResource(movie);
        }

        [HttpGet("{id:int}/releases")]
        [Produces("application/json")]
        public async Task<List<MovieReleaseResource>> GetMovieReleases(int id)
        {
            var releases = await _movieReleaseSearchService.Search(id, true);

            foreach (var release in releases)
            {
                _remoteMovieCache.Set(
                    GetReleaseCacheKey(release.Release.IndexerId, release.Release.Guid),
                    release,
                    TimeSpan.FromMinutes(30));
            }

            return releases.Select(MovieReleaseResource.FromRemoteMovie).ToList();
        }

        [HttpPost("{id:int}/grab")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<MovieReleaseResource> GrabMovieRelease(int id, [FromBody] MovieReleaseResource resource)
        {
            var movie = _movieService.GetMovie(id);
            var remoteMovie = _remoteMovieCache.Find(
                GetReleaseCacheKey(resource.IndexerId, resource.Guid));

            if (remoteMovie == null)
            {
                throw new MediaVisionClientException(
                    HttpStatusCode.NotFound,
                    "Couldn't find requested Movie release in cache, try searching again");
            }

            if (remoteMovie.Movie?.Id != movie.Id)
            {
                throw new MediaVisionClientException(
                    HttpStatusCode.BadRequest,
                    "Cached release does not map to the requested Movie");
            }

            remoteMovie.MovieRequested = true;
            remoteMovie.UserInvokedSearch = true;
            remoteMovie.ReleaseSource = ReleaseSourceType.InteractiveSearch;

            await _movieDownloadService.DownloadReport(remoteMovie, resource.DownloadClientId);
            return MovieReleaseResource.FromRemoteMovie(remoteMovie);
        }

        [HttpPost("{id:int}/grab-override")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<MovieReleaseResource> GrabMovieReleaseOverride(
            int id,
            [FromBody] MovieReleaseResource resource)
        {
            var movie = _movieService.GetMovie(id);

            // Never trust the posted title, release URL or decision status.
            // The search cache stores the original indexer report for 30 min.
            var remoteMovie = _remoteMovieCache.Find(
                GetReleaseCacheKey(resource.IndexerId, resource.Guid));

            if (remoteMovie == null)
            {
                throw new MediaVisionClientException(
                    HttpStatusCode.NotFound,
                    "Couldn't find requested Movie release in cache, try searching again");
            }

            if (remoteMovie.Movie?.Id != movie.Id)
            {
                throw new MediaVisionClientException(
                    HttpStatusCode.BadRequest,
                    "Cached release does not map to the requested Movie");
            }

            remoteMovie.MovieRequested = true;
            remoteMovie.UserInvokedSearch = true;
            remoteMovie.ReleaseSource = ReleaseSourceType.InteractiveSearch;

            try
            {
                // Immediately queue via the MOVIES manager only. No UI
                // confirmation, and no override of import safety checks.
                await _movieDownloadService.DownloadInteractiveOverride(
                    remoteMovie, resource.DownloadClientId);
            }
            catch (ReleaseDownloadException ex)
            {
                throw new MediaVisionClientException(HttpStatusCode.Conflict, ex.Message);
            }

            return MovieReleaseResource.FromRemoteMovie(remoteMovie);
        }

        private static string GetReleaseCacheKey(int indexerId, string guid)
        {
            return $"{indexerId}_{guid}";
        }

        private MovieResource ToResource(Movie movie)
        {
            var files = _movieFileService.GetFilesByMovie(movie.Id);
            return ToResource(movie, files.Count, files.Sum(file => file.Size));
        }

        private MovieResource ToResource(
            Movie movie,
            int movieFileCount,
            long sizeOnDisk,
            IReadOnlyDictionary<int, string> rootFolderPaths = null)
        {
            var resource = movie.ToResource();

            if (_mvArtwork.MoviesSelected && resource?.Id > 0)
            {
                // MovieResourceMapper normally returns the persisted Images
                // list by reference. NEVER modify persisted Movie metadata
                // while changing image URLs for presentation.
                resource.Images = (resource.Images ?? new List<MediaCover>())
                    .Select(image => new MediaCover
                    {
                        CoverType = image.CoverType,
                        RemoteUrl = image.RemoteUrl,
                        Url = image.Url
                    }).ToList();
                var poster = resource.Images.FirstOrDefault(image =>
                    image.CoverType == MediaCoverTypes.Poster);
                if (poster == null)
                {
                    poster = new MediaCover { CoverType = MediaCoverTypes.Poster };
                    resource.Images.Add(poster);
                }

                poster.Url = $"/ArtworkProxy/movie/{resource.Id}/-1/poster";
            }

            if (movie.RootFolderId > 0)
            {
                if (rootFolderPaths != null)
                {
                    if (rootFolderPaths.TryGetValue(movie.RootFolderId, out var rootPath))
                    {
                        resource.RootFolderPath = rootPath;
                    }
                }
                else
                {
                    // Single-record endpoints retain full existing semantics.
                    resource.RootFolderPath = _movieRootFolderService.Get(movie.RootFolderId).Path;
                }
            }

            resource.MovieFileCount = movieFileCount;
            resource.SizeOnDisk = sizeOnDisk;

            return resource;
        }
    }
}
