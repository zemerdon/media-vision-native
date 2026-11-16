using System;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Languages;
using MediaVision.Core.Parser;
using MediaVision.Core.Validation;

namespace MediaVision.Core.CustomFormats
{
    public class LanguageSpecificationValidator : AbstractValidator<LanguageSpecification>
    {
        public LanguageSpecificationValidator()
        {
            RuleFor(c => c.Value).Custom((value, context) =>
            {
                if (!Language.All.Any(o => o.Id == value))
                {
                    context.AddFailure(string.Format("Invalid Language condition value: {0}", value));
                }
            });
        }
    }

    public class LanguageSpecification : CustomFormatSpecificationBase
    {
        private static readonly LanguageSpecificationValidator Validator = new LanguageSpecificationValidator();

        public override int Order => 3;
        public override string ImplementationName => "Language";

        [FieldDefinition(1, Label = "CustomFormatsSpecificationLanguage", Type = FieldType.Select, SelectOptions = typeof(LanguageFieldConverter))]
        public int Value { get; set; }

        [FieldDefinition(1, Label = "CustomFormatsSpecificationExceptLanguage", HelpText = "CustomFormatsSpecificationExceptLanguageHelpText", Type = FieldType.Checkbox)]
        public bool ExceptLanguage { get; set; }

        public override bool IsSatisfiedBy(CustomFormatInput input)
        {
            if (Negate)
            {
                return IsSatisfiedByWithNegate(input);
            }

            return IsSatisfiedByWithoutNegate(input);
        }

        private Language GetComparedLanguage(CustomFormatInput input)
        {
            if (Value != Language.Original.Id)
            {
                return (Language)Value;
            }

            // Movie original languages are stored as ISO strings, unlike
            // Series originals, which already use the Language model.
            // Never fall back from one manager to the other.
            if (input.MovieInfo != null && input.Movie != null)
            {
                var original = input.Movie.OriginalLanguage?.Trim();
                if (!string.IsNullOrEmpty(original))
                {
                    return IsoLanguages.Find(original.ToLowerInvariant())?.Language ??
                        Language.All.FirstOrDefault(language =>
                            language.Name.Equals(original, StringComparison.OrdinalIgnoreCase)) ??
                        Language.Original;
                }

                return Language.Original;
            }

            if (input.EpisodeInfo != null && input.Series != null &&
                input.Series.OriginalLanguage != Language.Unknown)
            {
                return input.Series.OriginalLanguage;
            }

            return Language.Original;
        }

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            var comparedLanguage = GetComparedLanguage(input);

            if (ExceptLanguage)
            {
                return input.Languages?.Any(l => l != comparedLanguage) ?? false;
            }

            return input.Languages?.Contains(comparedLanguage) ?? false;
        }

        private bool IsSatisfiedByWithNegate(CustomFormatInput input)
        {
            var comparedLanguage = GetComparedLanguage(input);

            if (ExceptLanguage)
            {
                return !input.Languages?.Any(l => l != comparedLanguage) ?? false;
            }

            return !input.Languages?.Contains(comparedLanguage) ?? false;
        }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
