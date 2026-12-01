using System.Collections.Generic;
using MediaVision.Core.Movies.Credits;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Credits;

[V3ApiController("movie/credit")]
public class MovieCreditController :
    RestController<MovieCreditResource>
{
    private readonly IMovieCreditService _creditService;

    public MovieCreditController(
        IMovieCreditService creditService)
    {
        _creditService = creditService;
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieCreditResource> GetCredits(
        [FromQuery] int movieId)
    {
        return movieId > 0
            ? _creditService.AllForMovie(movieId).ToResource()
            : new List<MovieCreditResource>();
    }

    protected override MovieCreditResource GetResourceById(
        int id)
    {
        return _creditService.Get(id).ToResource();
    }
}
