using MediaVision.Common.Extensions;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/lookup")]
    public class MovieLookupController : Controller
    {
        private readonly IMovieMetadataProviderFactory _metadataProviderFactory;

        public MovieLookupController(IMovieMetadataProviderFactory metadataProviderFactory)
        {
            _metadataProviderFactory = metadataProviderFactory;
        }

        [HttpGet("imdb")]
        [Produces("application/json")]
        public MovieResource SearchByImdbId(string imdbId)
        {
            if (imdbId.IsNullOrWhiteSpace())
            {
                throw new BadRequestException("imdbId must be provided");
            }

            var provider = _metadataProviderFactory.GetProvider(MovieMetadataSource.Imdb);
            var movie = provider.GetMovieInfo(new Movie
            {
                ImdbId = imdbId,
                MetadataSource = MovieMetadataSource.Imdb
            });

            return movie.ToResource();
        }
    }
}
