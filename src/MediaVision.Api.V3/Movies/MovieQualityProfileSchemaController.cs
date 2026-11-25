using MediaVision.Core.Movies.Qualities;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/qualityprofile/schema")]
    public class MovieQualityProfileSchemaController : Controller
    {
        private readonly IMovieQualityProfileService _profileService;

        public MovieQualityProfileSchemaController(IMovieQualityProfileService profileService)
        {
            _profileService = profileService;
        }

        [HttpGet]
        public MovieQualityProfileResource GetSchema()
        {
            return MovieQualityProfileResource.FromModel(_profileService.GetDefaultProfile(string.Empty));
        }
    }
}
