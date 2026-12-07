using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Gotify;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Gotify
{
    public class MovieGotifySettingsValidator : AbstractValidator<MovieGotifySettings>
    {
        public MovieGotifySettingsValidator()
        {
            RuleFor(settings => settings.Server).IsValidUrl();
            RuleFor(settings => settings.AppToken).NotEmpty();
            RuleFor(settings => settings.Priority).InclusiveBetween(0, 10);
        }
    }

    // Movie credentials and presentation choices are independent persisted state.
    public class MovieGotifySettings : NotificationSettingsBase<MovieGotifySettings>
    {
        private static readonly MovieGotifySettingsValidator Validator = new();

        public MovieGotifySettings()
        {
            Priority = 5;
            IncludeImdbLink = true;
        }

        [FieldDefinition(0, Label = "NotificationsGotifySettingsServer", HelpText = "NotificationsGotifySettingsServerHelpText")]
        public string Server { get; set; }

        [FieldDefinition(1, Label = "NotificationsGotifySettingsAppToken", Privacy = PrivacyLevel.ApiKey, HelpText = "NotificationsGotifySettingsAppTokenHelpText")]
        public string AppToken { get; set; }

        [FieldDefinition(2, Label = "Priority", Type = FieldType.Select, SelectOptions = typeof(GotifyPriority))]
        public int Priority { get; set; }

        [FieldDefinition(3, Label = "NotificationsMovieGotifyIncludePoster", Type = FieldType.Checkbox)]
        public bool IncludePoster { get; set; }

        [FieldDefinition(4, Label = "NotificationsMovieGotifyIncludeImdbLink", Type = FieldType.Checkbox)]
        public bool IncludeImdbLink { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
