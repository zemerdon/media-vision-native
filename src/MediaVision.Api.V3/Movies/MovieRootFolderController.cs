using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Validation.Paths;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/rootfolder")]
    public class MovieRootFolderController : RestController<MovieRootFolderResource>
    {
        private readonly IMovieRootFolderService _rootFolderService;

        public MovieRootFolderController(
            IMovieRootFolderService rootFolderService,
            PathExistsValidator pathExistsValidator,
            FolderWritableValidator folderWritableValidator)
        {
            _rootFolderService = rootFolderService;

            SharedValidator.RuleFor(resource => resource.Path)
                .Cascade(CascadeMode.Stop)
                .IsValidPath()
                .SetValidator(pathExistsValidator)
                .SetValidator(folderWritableValidator);
        }

        protected override MovieRootFolderResource GetResourceById(int id)
        {
            return ToResource(_rootFolderService.Get(id));
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieRootFolderResource> GetRootFolders()
        {
            return _rootFolderService.All().Select(ToResource).ToList();
        }

        [RestPostById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<MovieRootFolderResource> CreateRootFolder([FromBody] MovieRootFolderResource resource)
        {
            var model = new MovieRootFolder
            {
                Path = resource.Path
            };

            return Created(_rootFolderService.Add(model).Id);
        }

        [RestDeleteById]
        public void DeleteRootFolder(int id)
        {
            _rootFolderService.Remove(id);
        }

        private static MovieRootFolderResource ToResource(MovieRootFolder model)
        {
            return new MovieRootFolderResource
            {
                Id = model.Id,
                Path = model.Path,
                Accessible = model.Accessible,
                IsEmpty = model.IsEmpty,
                FreeSpace = model.FreeSpace,
                TotalSpace = model.TotalSpace,
                UnmappedFolders = model.UnmappedFolders
            };
        }
    }
}
