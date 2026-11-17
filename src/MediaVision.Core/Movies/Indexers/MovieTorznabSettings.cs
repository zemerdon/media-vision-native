using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Equ;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Indexers;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Indexers
{
    public class MovieTorznabSettingsValidator : AbstractValidator<MovieTorznabSettings>
    {
        private static readonly Regex AdditionalParametersRegex = new(@"(&.+?\=.+?)+", RegexOptions.Compiled);

        public MovieTorznabSettingsValidator()
        {
            RuleFor(settings => settings.Categories)
                .NotEmpty()
                .WithMessage("At least one Movie category must be provided");

            RuleFor(settings => settings.BaseUrl).ValidRootUrl();
            RuleFor(settings => settings.ApiPath).ValidUrlBase("/api");
            RuleFor(settings => settings.AdditionalParameters)
                .Matches(AdditionalParametersRegex)
                .When(settings => !settings.AdditionalParameters.IsNullOrWhiteSpace());

            RuleFor(settings => settings.SeedCriteria).SetValidator(_ => new SeedCriteriaSettingsValidator());
        }
    }

    public class MovieTorznabSettings : MovieNewznabSettings, ITorrentIndexerSettings, IMovieRequiredIndexerFlagsSettings, IEquatable<MovieTorznabSettings>
    {
        private static readonly MovieTorznabSettingsValidator Validator = new();
        private static readonly MemberwiseEqualityComparer<MovieTorznabSettings> Comparer =
            MemberwiseEqualityComparer<MovieTorznabSettings>.ByProperties;

        public MovieTorznabSettings()
        {
            MinimumSeeders = IndexerDefaults.MINIMUM_SEEDERS;
        }

        [FieldDefinition(7, Type = FieldType.Number, Label = "IndexerSettingsMinimumSeeders", HelpText = "IndexerSettingsMinimumSeedersHelpText", Advanced = true)]
        public int MinimumSeeders { get; set; }

        [FieldDefinition(8)]
        public SeedCriteriaSettings SeedCriteria { get; set; } = new();

        [FieldDefinition(9, Type = FieldType.Checkbox, Label = "IndexerSettingsRejectBlocklistedTorrentHashes", HelpText = "IndexerSettingsRejectBlocklistedTorrentHashesHelpText", Advanced = true)]
        public bool RejectBlocklistedTorrentHashesWhileGrabbing { get; set; }

        [FieldDefinition(10, Type = FieldType.Checkbox, Label = "IndexerSettingsRejectTorrentFilesWithBlockedExtensions", HelpText = "IndexerSettingsRejectTorrentFilesWithBlockedExtensionsHelpText", Advanced = true)]
        public bool RejectTorrentFilesWithBlockedExtensionsWhileGrabbing { get; set; }

        [FieldDefinition(11, Type = FieldType.Select, SelectOptions = typeof(IndexerFlags), Label = "IndexerSettingsRequiredFlags", HelpText = "IndexerSettingsRequiredFlagsHelpText", Advanced = true)]
        public IEnumerable<int> RequiredFlags { get; set; } = Array.Empty<int>();

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }

        public bool Equals(MovieTorznabSettings other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieTorznabSettings);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
