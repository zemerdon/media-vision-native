using System;
using Equ;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.ThingiProvider;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.ImportLists.Custom
{
    public class MovieCustomImportListSettingsValidator :
        AbstractValidator<MovieCustomImportListSettings>
    {
        public MovieCustomImportListSettingsValidator()
        {
            RuleFor(settings => settings.BaseUrl).ValidRootUrl();
        }
    }

    public class MovieCustomImportListSettings :
        IProviderConfig,
        IEquatable<MovieCustomImportListSettings>
    {
        private static readonly MovieCustomImportListSettingsValidator Validator = new();
        private static readonly MemberwiseEqualityComparer<MovieCustomImportListSettings> Comparer =
            MemberwiseEqualityComparer<MovieCustomImportListSettings>.ByProperties;

        [FieldDefinition(
            0,
            Label = "ImportListsCustomListSettingsUrl",
            HelpText = "ImportListsCustomListSettingsUrlHelpText")]
        public string BaseUrl { get; set; } = string.Empty;

        public MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }

        public bool Equals(MovieCustomImportListSettings other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieCustomImportListSettings);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
