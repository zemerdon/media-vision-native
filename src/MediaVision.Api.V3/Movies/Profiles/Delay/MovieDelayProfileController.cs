using System.Collections.Generic;
using FluentValidation;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.Http.Validation;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Profiles.Delay;

[V3ApiController("movie/delayprofile")]
public class MovieDelayProfileController :
    RestController<MovieDelayProfileResource>
{
    private readonly IMovieDelayProfileService _delayProfileService;

    public MovieDelayProfileController(
        IMovieDelayProfileService delayProfileService,
        MovieDelayProfileTagInUseValidator tagInUseValidator)
    {
        _delayProfileService = delayProfileService;

        SharedValidator.RuleFor(resource => resource.Tags)
            .NotEmpty()
            .When(resource => resource.Id != 1);
        SharedValidator.RuleFor(resource => resource.Tags)
            .EmptyCollection<MovieDelayProfileResource, int>()
            .When(resource => resource.Id == 1);
        SharedValidator.RuleFor(resource => resource.Tags)
            .SetValidator(tagInUseValidator);
        SharedValidator.RuleFor(resource => resource.UsenetDelay)
            .GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(resource => resource.TorrentDelay)
            .GreaterThanOrEqualTo(0);

        SharedValidator.RuleFor(resource => resource)
            .Custom((resource, context) =>
            {
                if (!resource.EnableUsenet &&
                    !resource.EnableTorrent)
                {
                    context.AddFailure(
                        "Either Usenet or Torrent should be enabled");
                }
            });
    }

    [RestPostById]
    [Consumes("application/json")]
    public ActionResult<MovieDelayProfileResource> Create(
        [FromBody] MovieDelayProfileResource resource)
    {
        var model = _delayProfileService.Add(resource.ToModel());
        return Created(model.Id);
    }

    [RestDeleteById]
    public void DeleteProfile(int id)
    {
        if (id == 1)
        {
            throw new MethodNotAllowedException(
                "Cannot delete global Movie delay profile");
        }

        _delayProfileService.Delete(id);
    }

    [RestPutById]
    [Consumes("application/json")]
    public ActionResult<MovieDelayProfileResource> Update(
        [FromBody] MovieDelayProfileResource resource)
    {
        var model = resource.ToModel();
        _delayProfileService.Update(model);
        return Accepted(model.Id);
    }

    protected override MovieDelayProfileResource GetResourceById(int id)
    {
        return _delayProfileService.Get(id).ToResource();
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieDelayProfileResource> GetAll()
    {
        return _delayProfileService.All().ToResource();
    }

    [HttpPut("reorder/{id}")]
    public List<MovieDelayProfileResource> Reorder(
        [FromRoute] int id,
        [FromQuery] int? after)
    {
        ValidateId(id);

        return _delayProfileService.Reorder(id, after).ToResource();
    }
}
