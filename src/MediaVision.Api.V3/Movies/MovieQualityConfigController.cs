using FluentValidation;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("config/movie-quality")]
    public class MovieQualityConfigController : RestController<MovieQualityConfigResource>
    {
        private readonly IMovieQualityConfigService _qualityConfigService;

        public MovieQualityConfigController(IMovieQualityConfigService qualityConfigService)
        {
            _qualityConfigService = qualityConfigService;

            SharedValidator.RuleFor(resource => resource.DownloadPropersAndRepacks)
                .InclusiveBetween(
                    (int)ProperDownloadTypes.PreferAndUpgrade,
                    (int)ProperDownloadTypes.DoNotPrefer);
        }

        protected override MovieQualityConfigResource GetResourceById(int id)
        {
            return GetConfig();
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieQualityConfigResource GetConfig()
        {
            var config = _qualityConfigService.GetConfig();

            return new MovieQualityConfigResource
            {
                Id = config.Id,
                DownloadPropersAndRepacks = (int)config.DownloadPropersAndRepacks
            };
        }

        [RestPutById]
        public ActionResult<MovieQualityConfigResource> Update([FromBody] MovieQualityConfigResource resource)
        {
            _qualityConfigService.Save(new MovieQualityConfig
            {
                Id = resource.Id,
                DownloadPropersAndRepacks = (ProperDownloadTypes)resource.DownloadPropersAndRepacks
            });

            return Accepted(resource.Id);
        }
    }
}
