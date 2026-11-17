#pragma warning disable SA1117, SA1515
using System;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Movies;
using MediaVision.Core.Tv;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Http.Frontend.Mappers
{
    // Public image-only path, like existing /MediaCover. The MV API key
    // NEVER enters a URL or browser response. Only registered local library
    // IDs are eligible; requests cannot read arbitrary add-on resources.
    public class MvArtworkProxyMapper : IMapHttpRequestsToDisk
    {
        private static readonly Regex Pattern = new(
            @"^/ArtworkProxy/(?<manager>series|movie)/(?<id>[1-9][0-9]{0,8})/(?<season>-1|[0-9]{1,4})/poster$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly IMvArtworkClient _client;
        private readonly ISeriesService _seriesService;
        private readonly IMovieService _movieService;

        public MvArtworkProxyMapper(IMvArtworkClient client,
                                    ISeriesService seriesService,
                                    IMovieService movieService)
        {
            _client = client;
            _seriesService = seriesService;
            _movieService = movieService;
        }

        public string Map(string resourceUrl)
        {
            return null;
        }

        public bool CanHandle(string resourceUrl)
        {
            return resourceUrl.StartsWith("/ArtworkProxy/", StringComparison.Ordinal);
        }

        public Task<IActionResult> GetResponse(HttpContext context, string resourceUrl)
        {
            var match = Pattern.Match(resourceUrl);
            if (!match.Success ||
                !int.TryParse(match.Groups["id"].Value, out var id) ||
                !int.TryParse(match.Groups["season"].Value, out var season))
            {
                return Task.FromResult<IActionResult>(new NotFoundResult());
            }

            var manager = match.Groups["manager"].Value;
            var entity = manager == "movie" ? "movie" : season >= 0 ? "season" : "series";
            string remote = null;
            string localFallback = null;
            try
            {
                if (manager == "series" && _client.SeriesSelected)
                {
                    var item = _seriesService.GetSeries(id);
                    var covers = season >= 0
                        ? item.Seasons?.FirstOrDefault(s => s.SeasonNumber == season)?.Images
                        : item.Images;
                    if (season >= 0 && !item.Seasons.Any(s => s.SeasonNumber == season))
                    {
                        return Task.FromResult<IActionResult>(new NotFoundResult());
                    }

                    var poster = covers?.FirstOrDefault(c => c.CoverType == MediaCoverTypes.Poster);
                    remote = poster?.RemoteUrl;
                    if (poster != null)
                    {
                        // Preserve pre-existing Series local artwork even when
                        // the optional cache and upstream provider are offline.
                        localFallback = $"/MediaCover/{id}/poster.jpg";
                    }
                }
                else if (manager == "movie" && season == -1 && _client.MoviesSelected)
                {
                    var item = _movieService.GetMovie(id);
                    var poster = item.Images?.FirstOrDefault(c => c.CoverType == MediaCoverTypes.Poster);
                    remote = poster?.RemoteUrl;
                    if (string.IsNullOrWhiteSpace(remote) && MvArtworkClient.SafePosterUrl(poster?.Url))
                    {
                        remote = poster.Url;
                    }
                }
                else
                {
                    return Task.FromResult<IActionResult>(new NotFoundResult());
                }

                context.Response.Headers.CacheControl = "private, max-age=30";
                var cached = _client.Image(manager, entity, id, season);
                if (cached != null)
                {
                    return Task.FromResult<IActionResult>(
                        new FileContentResult(cached.Bytes, cached.MimeType));
                }

                // Fallback remains INSIDE the manager's own verified image
                // selection. No cross-manager provider or key is consulted.
                if (MvArtworkClient.SafePosterUrl(remote))
                {
                    return Task.FromResult<IActionResult>(new RedirectResult(remote));
                }

                if (localFallback != null)
                {
                    return Task.FromResult<IActionResult>(new RedirectResult(localFallback));
                }
            }
            catch (Exception)
            {
                // A deleted library item or unavailable add-on is not a
                // reason to expose an arbitrary poster or media file.
            }

            return Task.FromResult<IActionResult>(
                new StatusCodeResult((int)HttpStatusCode.NotFound));
        }
    }
}
