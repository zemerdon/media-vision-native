using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;
using MediaVision.Core.Validation.Paths;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieRootFolderSpecificationValidator :
    AbstractValidator<MovieRootFolderSpecification>
{
    public MovieRootFolderSpecificationValidator()
    {
        RuleFor(specification => specification.Value).IsValidPath();
    }
}

public class MovieRootFolderSpecification :
    MovieAutoTaggingSpecificationBase
{
    private static readonly MovieRootFolderSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Root Folder";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationRootFolder",
        Type = FieldType.MovieRootFolder)]
    public string Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie.RootFolderPath.PathEquals(Value);
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
