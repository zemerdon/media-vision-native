using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieQualityProfileSpecificationValidator :
    AbstractValidator<MovieQualityProfileSpecification>
{
    public MovieQualityProfileSpecificationValidator()
    {
        RuleFor(specification => specification.Value).GreaterThan(0);
    }
}

public class MovieQualityProfileSpecification :
    MovieAutoTaggingSpecificationBase
{
    private static readonly MovieQualityProfileSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Quality Profile";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationQualityProfile",
        Type = FieldType.MovieQualityProfile)]
    public int Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return Value == movie.QualityProfileId;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
