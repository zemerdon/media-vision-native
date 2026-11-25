using FluentValidation;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieMonitoredSpecificationValidator :
    AbstractValidator<MovieMonitoredSpecification>
{
}

public class MovieMonitoredSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieMonitoredSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Monitored";

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.Monitored;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
