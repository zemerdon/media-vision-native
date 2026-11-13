using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Api.V3.RemotePathMappings;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Validation.Paths;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/remotepathmapping")]
    public class MovieRemotePathMappingController : RestController<RemotePathMappingResource>
    {
        private readonly IMovieRemotePathMappingService _service;

        public MovieRemotePathMappingController(
            IMovieRemotePathMappingService service,
            PathExistsValidator pathExistsValidator,
            MappedNetworkDriveValidator mappedNetworkDriveValidator)
        {
            _service = service;

            SharedValidator.RuleFor(resource => resource.Host).NotEmpty();
            SharedValidator.RuleFor(resource => resource.RemotePath).NotEmpty();

            SharedValidator.RuleFor(resource => resource.RemotePath)
                .Must(remotePath =>
                    remotePath.IsNotNullOrWhiteSpace() &&
                    !remotePath.StartsWith(" "))
                .WithMessage("Remote Path '{PropertyValue}' must not start with a space");

            SharedValidator.RuleFor(resource => resource.RemotePath)
                .Must(remotePath =>
                    remotePath.IsNotNullOrWhiteSpace() &&
                    !remotePath.EndsWith(" "))
                .WithMessage("Remote Path '{PropertyValue}' must not end with a space");

            SharedValidator.RuleFor(resource => resource.LocalPath)
                .Cascade(CascadeMode.Stop)
                .IsValidPath()
                .SetValidator(mappedNetworkDriveValidator)
                .SetValidator(pathExistsValidator)
                .SetValidator(new SystemFolderValidator())
                .NotEqual("/")
                .WithMessage("Cannot be set to '/'");
        }

        protected override RemotePathMappingResource GetResourceById(int id)
        {
            return ToResource(_service.Get(id));
        }

        [RestPostById]
        [Consumes("application/json")]
        public ActionResult<RemotePathMappingResource> CreateMapping(
            [FromBody] RemotePathMappingResource resource)
        {
            return Created(_service.Add(ToModel(resource)).Id);
        }

        [HttpGet]
        [Produces("application/json")]
        public List<RemotePathMappingResource> GetMappings()
        {
            return _service.All().Select(ToResource).ToList();
        }

        [RestDeleteById]
        public void DeleteMapping(int id)
        {
            _service.Remove(id);
        }

        [RestPutById]
        public ActionResult<RemotePathMappingResource> UpdateMapping(
            [FromBody] RemotePathMappingResource resource)
        {
            return Accepted(ToResource(_service.Update(ToModel(resource))));
        }

        private static RemotePathMappingResource ToResource(MovieRemotePathMapping model)
        {
            return new RemotePathMappingResource
            {
                Id = model.Id,
                Host = model.Host,
                RemotePath = model.RemotePath,
                LocalPath = model.LocalPath
            };
        }

        private static MovieRemotePathMapping ToModel(RemotePathMappingResource resource)
        {
            return new MovieRemotePathMapping
            {
                Id = resource.Id,
                Host = resource.Host,
                RemotePath = resource.RemotePath,
                LocalPath = resource.LocalPath
            };
        }
    }
}
