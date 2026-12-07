using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieStudioSpecificationValidator : AbstractValidator<MovieStudioSpecification>
{
    public MovieStudioSpecificationValidator()
    {
        RuleFor(specification => specification.Value).NotEmpty();
    }
}

public class MovieStudioSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieStudioSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Studio";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationStudio",
        Type = FieldType.Tag)]
    public IEnumerable<string> Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return !string.IsNullOrWhiteSpace(movie?.Studio) &&
               Value?.Any(studio =>
                   string.Equals(studio?.Trim(), movie.Studio.Trim(), StringComparison.OrdinalIgnoreCase)) == true;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
