using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.AutoTagging;
using MediaVision.Core.Movies.AutoTagging.Specifications;
using MediaVision.Core.Movies.Tags;
using MediaVision.Core.Validation;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.AutoTagging;

[V3ApiController("movie/autotagging")]
public class MovieAutoTaggingController :
    RestController<MovieAutoTaggingResource>
{
    private readonly IMovieAutoTaggingService _autoTaggingService;
    private readonly List<IMovieAutoTaggingSpecification> _specifications;

    public MovieAutoTaggingController(
        IMovieAutoTaggingService autoTaggingService,
        List<IMovieAutoTaggingSpecification> specifications,
        IMovieTagService tagService)
    {
        _autoTaggingService = autoTaggingService;
        _specifications = specifications;

        SharedValidator.RuleFor(resource => resource.Name)
            .NotEmpty()
            .Must((resource, name) =>
                !_autoTaggingService.All().Any(
                    autoTag =>
                        autoTag.Name == name &&
                        autoTag.Id != resource.Id))
            .WithMessage("Must be unique.");

        SharedValidator.RuleFor(resource => resource.Tags).NotEmpty();
        SharedValidator.RuleFor(resource => resource.Specifications).NotEmpty();

        SharedValidator.RuleFor(resource => resource)
            .Custom((resource, context) =>
            {
                if (resource.Specifications.Empty())
                {
                    context.AddFailure(
                        "Must contain at least one Movie condition");
                }

                if (resource.Specifications.Any(
                    specification =>
                        specification.Name.IsNullOrWhiteSpace()))
                {
                    context.AddFailure(
                        "Movie condition name(s) cannot be empty");
                }

                var invalidTag = (resource.Tags ?? new HashSet<int>())
                    .FirstOrDefault(tagId =>
                        tagService.All().All(tag => tag.Id != tagId));
                if (invalidTag != 0)
                {
                    context.AddFailure(
                        nameof(MovieAutoTaggingResource.Tags),
                        $"Movie tag {invalidTag} does not exist");
                }
            });
    }

    protected override MovieAutoTaggingResource GetResourceById(int id)
    {
        return _autoTaggingService.GetById(id).ToResource();
    }

    [RestPostById]
    [Consumes("application/json")]
    public ActionResult<MovieAutoTaggingResource> Create(
        [FromBody] MovieAutoTaggingResource resource)
    {
        var model = resource.ToModel(_specifications);
        Validate(model);
        return Created(_autoTaggingService.Insert(model).Id);
    }

    [RestPutById]
    [Consumes("application/json")]
    public ActionResult<MovieAutoTaggingResource> Update(
        [FromBody] MovieAutoTaggingResource resource)
    {
        var model = resource.ToModel(_specifications);
        Validate(model);
        _autoTaggingService.Update(model);
        return Accepted(model.Id);
    }

    [HttpGet]
    [Produces("application/json")]
    public List<MovieAutoTaggingResource> GetAll()
    {
        return _autoTaggingService.All().ToResource();
    }

    [RestDeleteById]
    public void DeleteAutoTag(int id)
    {
        _autoTaggingService.Delete(id);
    }

    [HttpGet("schema")]
    public object GetTemplates()
    {
        return _specifications
            .OrderBy(specification => specification.Order)
            .Select(specification => specification.ToSchema())
            .ToList();
    }

    private static void Validate(MovieAutoTag definition)
    {
        foreach (var validationResult in
                 definition.Specifications.Select(
                     specification => specification.Validate()))
        {
            VerifyValidationResult(validationResult);
        }
    }

    private static void VerifyValidationResult(
        ValidationResult validationResult)
    {
        var result = new MediaVisionValidationResult(validationResult.Errors);
        if (!result.IsValid)
        {
            throw new ValidationException(result.Errors);
        }
    }
}
