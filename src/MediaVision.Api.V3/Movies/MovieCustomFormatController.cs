using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using MediaVision.Api.V3.CustomFormats;
using MediaVision.Common.Extensions;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Validation;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/customformat")]
    public class MovieCustomFormatController : RestController<CustomFormatResource>
    {
        private static readonly HashSet<Type> MovieSpecificationTypes = new()
        {
            typeof(IndexerFlagSpecification),
            typeof(LanguageSpecification),
            typeof(EditionSpecification),
            typeof(ReleaseGroupSpecification),
            typeof(ReleaseTitleSpecification),
            typeof(ResolutionSpecification),
            typeof(SizeSpecification),
            typeof(SourceSpecification)
        };

        private readonly IMovieCustomFormatService _formatService;
        private readonly List<ICustomFormatSpecification> _specifications;

        public MovieCustomFormatController(
            IMovieCustomFormatService formatService,
            List<ICustomFormatSpecification> specifications)
        {
            _formatService = formatService;
            _specifications = specifications
                .Where(specification => MovieSpecificationTypes.Contains(specification.GetType()))
                .ToList();

            SharedValidator.RuleFor(resource => resource.Name).NotEmpty();
            SharedValidator.RuleFor(resource => resource.Name)
                .Must((resource, name) =>
                    !_formatService.All().Any(format => format.Name == name && format.Id != resource.Id))
                .WithMessage("Must be unique.");

            SharedValidator.RuleFor(resource => resource.Specifications).NotEmpty();
            SharedValidator.RuleFor(resource => resource)
                .Custom((customFormat, context) =>
                {
                    if (!customFormat.Specifications.Any())
                    {
                        context.AddFailure("Must contain at least one Movie condition");
                    }

                    if (customFormat.Specifications.Any(specification => specification.Name.IsNullOrWhiteSpace()))
                    {
                        context.AddFailure("Condition name(s) cannot be empty or consist of only spaces");
                    }

                    var allowed = _specifications.Select(specification => specification.GetType().Name).ToHashSet();
                    if (customFormat.Specifications.Any(specification => !allowed.Contains(specification.Implementation)))
                    {
                        context.AddFailure("Movie Custom Format contains a Series-only or unsupported condition");
                    }
                });
        }

        protected override CustomFormatResource GetResourceById(int id)
        {
            return _formatService.GetById(id).ToResource(true);
        }

        [HttpGet]
        [Produces("application/json")]
        public List<CustomFormatResource> GetAll()
        {
            return _formatService.All().ToResource(true);
        }

        [RestPostById]
        [Consumes("application/json")]
        public ActionResult<CustomFormatResource> Create([FromBody] CustomFormatResource resource)
        {
            var model = ToMovieModel(resource);
            Validate(model);
            return Created(_formatService.Insert(model).Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        public ActionResult<CustomFormatResource> Update([FromBody] CustomFormatResource resource)
        {
            var model = ToMovieModel(resource);
            Validate(model);
            _formatService.Update(model);
            return Accepted(model.Id);
        }

        [RestDeleteById]
        public void DeleteFormat(int id)
        {
            _formatService.Delete(id);
        }

        [HttpGet("schema")]
        public List<CustomFormatSpecificationSchema> GetTemplates()
        {
            var schema = _specifications
                .OrderBy(specification => specification.Order)
                .Select(specification => specification.ToSchema())
                .ToList();

            var presets = GetPresets().ToList();

            foreach (var item in schema)
            {
                item.Presets = presets
                    .Where(preset => preset.GetType().Name == item.Implementation)
                    .Select(preset => preset.ToSchema())
                    .ToList();
            }

            return schema;
        }

        private MovieCustomFormat ToMovieModel(CustomFormatResource resource)
        {
            var model = resource.ToModel(_specifications);

            return new MovieCustomFormat
            {
                Id = model.Id,
                Name = model.Name,
                IncludeCustomFormatWhenRenaming = model.IncludeCustomFormatWhenRenaming,
                Specifications = model.Specifications
            };
        }

        private static void Validate(MovieCustomFormat definition)
        {
            foreach (var validationResult in definition.Specifications.Select(specification => specification.Validate()))
            {
                VerifyValidationResult(validationResult);
            }
        }

        private static void VerifyValidationResult(ValidationResult validationResult)
        {
            var result = new MediaVisionValidationResult(validationResult.Errors);

            if (!result.IsValid)
            {
                throw new ValidationException(result.Errors);
            }
        }

        private IEnumerable<ICustomFormatSpecification> GetPresets()
        {
            yield return new ReleaseTitleSpecification
            {
                Name = "x264",
                Value = @"(x|h)\.?264"
            };

            yield return new ReleaseTitleSpecification
            {
                Name = "x265",
                Value = @"(((x|h)\.?265)|(HEVC))"
            };

            foreach (var format in _formatService.All())
            {
                foreach (var condition in format.Specifications)
                {
                    var preset = condition.Clone();
                    preset.Name = $"{format.Name}: {preset.Name}";
                    yield return preset;
                }
            }
        }
    }
}
