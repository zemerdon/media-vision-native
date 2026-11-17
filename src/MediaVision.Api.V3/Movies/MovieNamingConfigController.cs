using FluentValidation;
using MediaVision.Core.Organizer;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("config/movie-naming")]
    public class MovieNamingConfigController : RestController<MovieNamingConfigResource>
    {
        private readonly IMovieNamingConfigService _namingConfigService;
        private readonly IMovieNamingSampleService _namingSampleService;

        public MovieNamingConfigController(
            IMovieNamingConfigService namingConfigService,
            IMovieNamingSampleService namingSampleService)
        {
            _namingConfigService = namingConfigService;
            _namingSampleService = namingSampleService;

            SharedValidator.RuleFor(resource => resource.MovieFolderFormat)
                           .NotEmpty();

            SharedValidator.RuleFor(resource => resource.StandardMovieFormat)
                           .NotEmpty()
                           .When(resource => resource.RenameMovies);

            SharedValidator.RuleFor(resource => resource.ColonReplacementFormat)
                           .InclusiveBetween((int)ColonReplacementFormat.Delete, (int)ColonReplacementFormat.Custom);
        }

        protected override MovieNamingConfigResource GetResourceById(int id)
        {
            return GetNamingConfig();
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieNamingConfigResource GetNamingConfig()
        {
            return ToResource(_namingConfigService.GetConfig());
        }

        [RestPutById]
        public ActionResult<MovieNamingConfigResource> UpdateNamingConfig([FromBody] MovieNamingConfigResource resource)
        {
            _namingConfigService.Save(ToModel(resource));
            return Accepted(resource.Id);
        }

        [HttpGet("examples")]
        [Produces("application/json")]
        public MovieNamingExampleResource GetExamples(
            [FromQuery] MovieNamingConfigResource settings)
        {
            var namingConfig = settings == null || settings.Id == 0
                ? _namingConfigService.GetConfig()
                : ToModel(settings);

            return new MovieNamingExampleResource
            {
                MovieExample = _namingSampleService.GetMovieExample(namingConfig),
                MovieFolderExample = _namingSampleService.GetMovieFolderExample(namingConfig)
            };
        }

        private static MovieNamingConfigResource ToResource(MovieNamingConfig model)
        {
            return new MovieNamingConfigResource
            {
                Id = model.Id,
                RenameMovies = model.RenameMovies,
                ReplaceIllegalCharacters = model.ReplaceIllegalCharacters,
                ColonReplacementFormat = (int)model.ColonReplacementFormat,
                CustomColonReplacementFormat = model.CustomColonReplacementFormat,
                StandardMovieFormat = model.StandardMovieFormat,
                MovieFolderFormat = model.MovieFolderFormat
            };
        }

        private static MovieNamingConfig ToModel(MovieNamingConfigResource resource)
        {
            return new MovieNamingConfig
            {
                Id = resource.Id,
                RenameMovies = resource.RenameMovies,
                ReplaceIllegalCharacters = resource.ReplaceIllegalCharacters,
                ColonReplacementFormat = (ColonReplacementFormat)resource.ColonReplacementFormat,
                CustomColonReplacementFormat = resource.CustomColonReplacementFormat ?? string.Empty,
                StandardMovieFormat = resource.StandardMovieFormat,
                MovieFolderFormat = resource.MovieFolderFormat
            };
        }
    }
}
