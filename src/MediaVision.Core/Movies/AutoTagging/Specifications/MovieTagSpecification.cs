using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieTagSpecificationValidator :
    AbstractValidator<MovieTagSpecification>
{
    public MovieTagSpecificationValidator()
    {
        RuleFor(specification => specification.Value).GreaterThan(0);
    }
}

public class MovieTagSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieTagSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Tag";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationTag",
        Type = FieldType.MovieTag)]
    public int Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.Tags.Contains(Value);
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
