using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieRuntimeSpecificationValidator :
    AbstractValidator<MovieRuntimeSpecification>
{
    public MovieRuntimeSpecificationValidator()
    {
        RuleFor(specification => specification.Min)
            .GreaterThanOrEqualTo(0);
        RuleFor(specification => specification.Max)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .GreaterThanOrEqualTo(specification => specification.Min);
    }
}

public class MovieRuntimeSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieRuntimeSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Runtime";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationMinimumRuntime",
        Type = FieldType.Number,
        Unit = "minutes")]
    public int Min { get; set; }

    [FieldDefinition(
        2,
        Label = "AutoTaggingSpecificationMaximumRuntime",
        Type = FieldType.Number,
        Unit = "minutes")]
    public int Max { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.Runtime >= Min && movie.Runtime <= Max;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
