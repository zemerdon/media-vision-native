using System.Collections.Generic;
using MediaVision.Core.Movies.Tags;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Tags
{
    [V3ApiController("movie/tag/detail")]
    public class MovieTagDetailsController : RestController<MovieTagDetailsResource>
    {
        private readonly IMovieTagService _tagService;

        public MovieTagDetailsController(IMovieTagService tagService)
        {
            _tagService = tagService;
        }

        protected override MovieTagDetailsResource GetResourceById(int id)
        {
            return _tagService.Details(id).ToResource();
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieTagDetailsResource> GetAll()
        {
            return _tagService.Details().ToResource();
        }
    }
}
