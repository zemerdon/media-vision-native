using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.ThingiProvider;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Metadata.Consumers.Xbmc
{
    public class MovieXbmcMetadataSettingsValidator :
        AbstractValidator<MovieXbmcMetadataSettings>
    {
    }

    public class MovieXbmcMetadataSettings : IProviderConfig
    {
        private static readonly MovieXbmcMetadataSettingsValidator Validator =
            new();

        public MovieXbmcMetadataSettings()
        {
            MovieMetadata = true;
            UseMovieNfo = false;
            MovieMetadataUrl = false;
        }

        [FieldDefinition(
            0,
            Label = "MetadataSettingsMovieMetadata",
            Type = FieldType.Checkbox,
            Section = Extras.Metadata.MetadataSectionType.Metadata,
            HelpText = "MovieMetadataKodiMetadataHelpText")]
        public bool MovieMetadata { get; set; }

        [FieldDefinition(
            1,
            Label = "MetadataSettingsMovieMetadataNfo",
            Type = FieldType.Checkbox,
            Section = Extras.Metadata.MetadataSectionType.Metadata,
            HelpText = "MovieMetadataKodiNfoHelpText")]
        public bool UseMovieNfo { get; set; }

        [FieldDefinition(
            2,
            Label = "MetadataSettingsMovieMetadataUrl",
            Type = FieldType.Checkbox,
            Section = Extras.Metadata.MetadataSectionType.Metadata,
            HelpText = "MovieMetadataKodiUrlHelpText",
            Advanced = true)]
        public bool MovieMetadataUrl { get; set; }

        public bool IsValid => true;

        public MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
