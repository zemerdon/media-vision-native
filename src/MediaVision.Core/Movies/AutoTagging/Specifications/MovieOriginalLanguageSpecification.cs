using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public class MovieOriginalLanguageSpecificationValidator :
    AbstractValidator<MovieOriginalLanguageSpecification>
{
    public MovieOriginalLanguageSpecificationValidator()
    {
        RuleFor(specification => specification.Value).NotEmpty();
    }
}

public class MovieOriginalLanguageSpecification : MovieAutoTaggingSpecificationBase
{
    private static readonly MovieOriginalLanguageSpecificationValidator Validator = new();

    public override int Order => 1;
    public override string ImplementationName => "Original Language";

    // Movie owns language-code metadata. Do not translate it through Series
    // language-profile IDs or operational settings.
    [FieldDefinition(
        1,
        Label = "AutoTaggingSpecificationOriginalLanguage",
        Type = FieldType.Tag)]
    public IEnumerable<string> Value { get; set; }

    protected override bool IsSatisfiedByWithoutNegate(Movie movie)
    {
        return !string.IsNullOrWhiteSpace(movie?.OriginalLanguage) &&
               Value?.Any(language =>
                   string.Equals(language?.Trim(), movie.OriginalLanguage.Trim(), StringComparison.OrdinalIgnoreCase)) == true;
    }

    public override MediaVisionValidationResult Validate()
    {
        return new MediaVisionValidationResult(Validator.Validate(this));
    }
}
