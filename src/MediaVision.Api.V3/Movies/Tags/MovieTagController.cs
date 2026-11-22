using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentValidation;
using MediaVision.Core.Datastore.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.Tags;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Tags
{
    [V3ApiController("movie/tag")]
    public class MovieTagController :
        RestControllerWithSignalR<MovieTagResource, MovieTag>,
        IHandle<MovieTagsUpdatedEvent>
    {
        private readonly IMovieTagService _tagService;

        public MovieTagController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieTagService tagService)
            : base(signalRBroadcaster)
        {
            _tagService = tagService;

            SharedValidator.RuleFor(resource => resource.Label)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .Matches("^[a-z0-9-]+$", RegexOptions.IgnoreCase)
                .WithMessage("Allowed characters a-z, 0-9 and -");
        }

        protected override MovieTagResource GetResourceById(int id)
        {
            return _tagService.GetTag(id).ToResource();
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieTagResource> GetAll()
        {
            return _tagService.All().ToResource();
        }

        [RestPostById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<MovieTagResource> Create([FromBody] MovieTagResource resource)
        {
            return Created(_tagService.Add(resource.ToModel()).Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        public ActionResult<MovieTagResource> Update([FromBody] MovieTagResource resource)
        {
            _tagService.Update(resource.ToModel());
            return Accepted(resource.Id);
        }

        [RestDeleteById]
        public void DeleteTag(int id)
        {
            _tagService.Delete(id);
        }

        [NonAction]
        public void Handle(MovieTagsUpdatedEvent message)
        {
            BroadcastResourceChange(ModelAction.Sync);
        }
    }
}
