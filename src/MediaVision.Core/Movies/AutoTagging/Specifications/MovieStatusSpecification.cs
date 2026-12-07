using System;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieStatusSpecificationValidator :
    AbstractValidator<MovieStatusSpecification>
{
    public MovieStatusSpecificationValidator()
    {
        RuleFor(specification => specification.Status)
            .Custom((status, context) =>
            {
                if (!Enum.IsDefined(typeof(MovieStatusType), status))
                {
                    context.AddFailure(
                        $"Invalid Movie status condition value: {status}");
                }
            });
    }
}

public class MovieStatusSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieStatusSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Status";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationStatus",
        Type = FieldType.Select,
        SelectOptions = typeof(MovieStatusType))]
    public int Status { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.Status == (MovieStatusType)Status;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
