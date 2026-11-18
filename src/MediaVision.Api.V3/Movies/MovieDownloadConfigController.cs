using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("config/movie-download")]
    public class MovieDownloadConfigController : RestController<MovieDownloadConfigResource>
    {
        private readonly IMovieDownloadConfigService _configService;

        public MovieDownloadConfigController(IMovieDownloadConfigService configService)
        {
            _configService = configService;
        }

        protected override MovieDownloadConfigResource GetResourceById(int id)
        {
            return GetConfig();
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieDownloadConfigResource GetConfig()
        {
            var config = _configService.GetConfig();
            return new MovieDownloadConfigResource
            {
                Id = config.Id,
                EnableCompletedDownloadHandling = config.EnableCompletedDownloadHandling,
                CopyUsingHardlinks = config.CopyUsingHardlinks,
                AutoRedownloadFailed = config.AutoRedownloadFailed,
                AutoRedownloadFailedFromInteractiveSearch = config.AutoRedownloadFailedFromInteractiveSearch
            };
        }

        [RestPutById]
        public ActionResult<MovieDownloadConfigResource> Update([FromBody] MovieDownloadConfigResource resource)
        {
            _configService.Save(new MovieDownloadConfig
            {
                Id = resource.Id,
                EnableCompletedDownloadHandling = resource.EnableCompletedDownloadHandling,
                CopyUsingHardlinks = resource.CopyUsingHardlinks,
                AutoRedownloadFailed = resource.AutoRedownloadFailed,
                AutoRedownloadFailedFromInteractiveSearch = resource.AutoRedownloadFailedFromInteractiveSearch
            });

            return Accepted(resource);
        }
    }
}
