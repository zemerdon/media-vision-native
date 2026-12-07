using FluentValidation;
using MediaVision.Core.Qualities;

namespace MediaVision.Api.V5.Profiles.Quality;

public class QualityProfileResourceValidator : AbstractValidator<QualityProfileResource>
{
    public QualityProfileResourceValidator()
    {
        // Duplicate custom-format entries would double-count scoring.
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

        // Groups store their individual qualities in Items, not in the
        // group's own nullable size fields.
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
            .GreaterThanOrEqualTo(c => c.PreferredSize ?? c.MinSize ?? QualityDefinitionLimits.Min)
            .WithErrorCode("GreaterThanOrEqualTo")
            .LessThanOrEqualTo(QualityDefinitionLimits.Max)
            .WithErrorCode("LessThanOrEqualTo")
            .When(c => c.MaxSize is not null);
    }
}
