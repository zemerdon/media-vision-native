using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieKeywordSpecificationValidator : AbstractValidator<MovieKeywordSpecification>
{
    public MovieKeywordSpecificationValidator()
    {
        RuleFor(specification => specification.Value).NotEmpty();
    }
}

public class MovieKeywordSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieKeywordSpecificationValidator Validator = new();

    public override int Order => 2;
    public override string ImplementationName => "Keyword";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationKeyword",
        Type = FieldType.Tag)]
    public IEnumerable<string> Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie?.Keywords?.Any(keyword =>
            Value?.ContainsIgnoreCase(keyword) == true) ?? false;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
