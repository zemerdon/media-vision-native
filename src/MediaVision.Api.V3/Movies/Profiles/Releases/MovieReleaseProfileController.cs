using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Profiles.Releases;
using MediaVision.Core.Movies.Tags;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Profiles.Releases;

[V3ApiController("movie/releaseprofile")]
public class MovieReleaseProfileController :
    RestController<MovieReleaseProfileResource>
{
    private readonly IMovieReleaseProfileService _releaseProfileService;

    public MovieReleaseProfileController(
        IMovieReleaseProfileService releaseProfileService,
        IMovieIndexerFactory indexerFactory,
        IMovieTagService tagService)
    {
        _releaseProfileService = releaseProfileService;

        SharedValidator.RuleFor(resource => resource)
            .Custom((resource, context) =>
            {
                if (resource.Required.Empty() && resource.Ignored.Empty())
                {
                    context.AddFailure(
                        nameof(MovieReleaseProfileResource.Required),
                        "'Must contain' or 'Must not contain' is required");
                }

                if (resource.Required.Any(term => term.IsNullOrWhiteSpace()))
                {
                    context.AddFailure(
                        nameof(MovieReleaseProfileResource.Required),
                        "'Must contain' should not contain an empty term");
                }

                if (resource.Ignored.Any(term => term.IsNullOrWhiteSpace()))
                {
                    context.AddFailure(
                        nameof(MovieReleaseProfileResource.Ignored),
                        "'Must not contain' should not contain an empty term");
                }

                if (resource.Enabled &&
                    resource.IndexerId != 0 &&
                    !indexerFactory.Exists(resource.IndexerId))
                {
                    context.AddFailure(
                        nameof(MovieReleaseProfileResource.IndexerId),
                        "Movie indexer does not exist");
                }

                var invalidTag = (resource.Tags ?? new HashSet<int>())
                    .FirstOrDefault(tagId =>
                        tagService.All().All(tag => tag.Id != tagId));
                if (invalidTag != 0)
                {
                    context.AddFailure(
                        nameof(MovieReleaseProfileResource.Tags),
                        $"Movie tag {invalidTag} does not exist");
                }
            });
    }

    [RestPostById]
    [Consumes("application/json")]
    public ActionResult<MovieReleaseProfileResource> Create(
        [FromBody] MovieReleaseProfileResource resource)
    {
        var model = _releaseProfileService.Add(resource.ToModel());
        return Created(model.Id);
    }

    [RestDeleteById]
    public void DeleteProfile(int id)
    {
        _releaseProfileService.Delete(id);
    }

    [RestPutById]
    [Consumes("application/json")]
    public ActionResult<MovieReleaseProfileResource> Update(
        [FromBody] MovieReleaseProfileResource resource)
    {
        var model = resource.ToModel();
        _releaseProfileService.Update(model);
        return Accepted(model.Id);
    }

    protected override MovieReleaseProfileResource GetResourceById(int id)
    {
        return _releaseProfileService.Get(id).ToResource();
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieReleaseProfileResource> GetAll()
    {
        return _releaseProfileService.All().ToResource();
    }
}
