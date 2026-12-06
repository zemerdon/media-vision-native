using System.Linq;
using FluentValidation;
using MediaVision.Core.Qualities;

namespace MediaVision.Api.V3.Profiles.Quality;

public class QualityProfileResourceValidator : AbstractValidator<QualityProfileResource>
{
    public QualityProfileResourceValidator()
    {
        // Each Custom Format has exactly one score entry. Duplicate IDs
        // silently double-count in QualityProfile.CalculateCustomFormatScore.
        // Shared validation only; Series and Movies retain separate profiles.
        RuleFor(c => c.FormatItems)
            .Must(items => items == null ||
                items.Select(item => item.Format).Distinct().Count() == items.Count)
            .WithMessage("A Custom Format may only appear once in a quality profile.");

        RuleForEach(c => c.Items)
            .SetValidator(new QualityProfileQualityItemResourceValidator());
    }
}

public class QualityProfileQualityItemResourceValidator : AbstractValidator<QualityProfileQualityItemResource>
{
    public QualityProfileQualityItemResourceValidator()
    {
        Include(new QualityProfileItemSizeLimitValidator());

        // Size limits live on qualities inside a group as well as on
        // top-level qualities. Group containers have no size limits.
        RuleForEach(c => c.Items)
            .SetValidator(new QualityProfileItemSizeLimitValidator());
    }
}

public class QualityProfileItemSizeLimitValidator : AbstractValidator<QualityProfileQualityItemResource>
{
    public QualityProfileItemSizeLimitValidator()
    {
        RuleFor(c => c.MinSize)
            .GreaterThanOrEqualTo(QualityDefinitionLimits.Min)
            .WithErrorCode("GreaterThanOrEqualTo")
            .LessThanOrEqualTo(c => c.MaxSize ?? QualityDefinitionLimits.Max)
            .WithErrorCode("LessThanOrEqualTo")
            .When(c => c.MinSize is not null);

        RuleFor(c => c.PreferredSize)
            .GreaterThanOrEqualTo(c => c.MinSize ?? QualityDefinitionLimits.Min)
            .WithErrorCode("GreaterThanOrEqualTo")
            .LessThanOrEqualTo(c => c.MaxSize ?? QualityDefinitionLimits.Max)
            .WithErrorCode("LessThanOrEqualTo")
            .When(c => c.PreferredSize is not null);

        RuleFor(c => c.MaxSize)
            .GreaterThanOrEqualTo(c => c.PreferredSize ?? QualityDefinitionLimits.Min)
            .WithErrorCode("GreaterThanOrEqualTo")
            .LessThanOrEqualTo(QualityDefinitionLimits.Max)
            .WithErrorCode("LessThanOrEqualTo")
            .When(c => c.MaxSize is not null);
    }
}
