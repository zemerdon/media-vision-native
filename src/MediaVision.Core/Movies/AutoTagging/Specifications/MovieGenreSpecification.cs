using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieGenreSpecificationValidator :
    AbstractValidator<MovieGenreSpecification>
{
    public MovieGenreSpecificationValidator()
    {
        RuleFor(specification => specification.Value).NotEmpty();
    }
}

public class MovieGenreSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieGenreSpecificationValidator Validator = new();

    public override int Order => 2;
    public override string ImplementationName => "Genre";

    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationGenre",
        Type = FieldType.Tag)]
    public IEnumerable<string> Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return movie?.Genres?.Any(
            genre => Value.ContainsIgnoreCase(genre)) ?? false;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
