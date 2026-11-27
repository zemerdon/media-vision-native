using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Equ;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Indexers;
using MediaVision.Core.Languages;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Indexers
{
    public class MovieNewznabSettingsValidator : AbstractValidator<MovieNewznabSettings>
    {
        private static readonly string[] ApiKeyAllowList =
        {
            "nzbs.org",
            "nzb.life",
            "dognzb.cr",
            "nzbplanet.net",
            "nzbid.org",
            "nzbndx.com",
            "nzbindex.in"
        };

        private static readonly Regex AdditionalParametersRegex = new(@"(&.+?\=.+?)+", RegexOptions.Compiled);

        public MovieNewznabSettingsValidator()
        {
            RuleFor(settings => settings.Categories)
                .NotEmpty()
                .WithMessage("At least one Movie category must be provided");

            RuleFor(settings => settings.BaseUrl).ValidRootUrl();
            RuleFor(settings => settings.ApiPath).ValidUrlBase("/api");
            RuleFor(settings => settings.ApiKey)
                .NotEmpty()
                .When(ShouldHaveApiKey);
            RuleFor(settings => settings.AdditionalParameters)
                .Matches(AdditionalParametersRegex)
                .When(settings => !settings.AdditionalParameters.IsNullOrWhiteSpace());
        }

        private static bool ShouldHaveApiKey(MovieNewznabSettings settings)
        {
            return settings.BaseUrl != null &&
                   ApiKeyAllowList.Any(host => settings.BaseUrl.ToLowerInvariant().Contains(host));
        }
    }

    public class MovieNewznabSettings : PropertywiseEquatable<MovieNewznabSettings>, IIndexerSettings
    {
        private static readonly MovieNewznabSettingsValidator Validator = new();

        public MovieNewznabSettings()
        {
            ApiPath = "/api";
            Categories = new[] { 2000, 2010, 2020, 2030, 2040, 2045, 2050, 2060 };
            MultiLanguages = Array.Empty<int>();
            FailDownloads = Array.Empty<int>();
        }

        [FieldDefinition(0, Label = "URL")]
        public string BaseUrl { get; set; }

        [FieldDefinition(1, Label = "IndexerSettingsApiPath", HelpText = "IndexerSettingsApiPathHelpText", Advanced = true)]
        [FieldToken(TokenField.HelpText, "IndexerSettingsApiPath", "url", "/api")]
        public string ApiPath { get; set; }

        [FieldDefinition(2, Label = "ApiKey", Privacy = PrivacyLevel.ApiKey)]
        public string ApiKey { get; set; }

        [FieldDefinition(3, Label = "IndexerSettingsMovieCategories", Type = FieldType.Select, SelectOptionsProviderAction = "newznabCategories", HelpText = "IndexerSettingsMovieCategoriesHelpText")]
        public IEnumerable<int> Categories { get; set; }

        [FieldDefinition(4, Label = "IndexerSettingsAdditionalParameters", HelpText = "IndexerSettingsAdditionalNewznabParametersHelpText", Advanced = true)]
        public string AdditionalParameters { get; set; }

        [FieldDefinition(5, Type = FieldType.Select, SelectOptions = typeof(RealLanguageFieldConverter), Label = "IndexerSettingsMultiLanguageRelease", HelpText = "IndexerSettingsMultiLanguageReleaseHelpText", Advanced = true)]
        public IEnumerable<int> MultiLanguages { get; set; }

        [FieldDefinition(6, Type = FieldType.Select, SelectOptions = typeof(FailDownloads), Label = "IndexerSettingsFailDownloads", HelpText = "IndexerSettingsFailDownloadsHelpText", Advanced = true)]
        public IEnumerable<int> FailDownloads { get; set; }

        public virtual MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
