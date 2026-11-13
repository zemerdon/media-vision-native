using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieYearSpecificationValidator :
    AbstractValidator<MovieYearSpecification>
{
    public MovieYearSpecificationValidator()
    {
        RuleFor(specification => specification.Min)
            .NotEmpty()
            .GreaterThan(0);
        RuleFor(specification => specification.Max)
            .NotEmpty()
            .GreaterThanOrEqualTo(specification => specification.Min);
    }
}

public class MovieYearSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieYearSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Year";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationMinimumYear",
        Type = FieldType.Number)]
    public int Min { get; set; }

    [FieldDefinition(
        2,
        Label = "AutoTaggingSpecificationMaximumYear",
        Type = FieldType.Number)]
    public int Max { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.Year >= Min && movie.Year <= Max;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
