using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Notifications;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Discord
{
    public class MovieDiscordSettingsValidator : AbstractValidator<MovieDiscordSettings>
    {
        public MovieDiscordSettingsValidator()
        {
            RuleFor(settings => settings.WebHookUrl).IsValidUrl();
        }
    }

    public class MovieDiscordSettings : NotificationSettingsBase<MovieDiscordSettings>
    {
        private static readonly MovieDiscordSettingsValidator Validator = new();

        [FieldDefinition(0, Label = "NotificationsSettingsWebhookUrl", HelpText = "NotificationsDiscordSettingsWebhookUrlHelpText")]
        public string WebHookUrl { get; set; }

        [FieldDefinition(1, Label = "Username", Privacy = PrivacyLevel.UserName, HelpText = "NotificationsDiscordSettingsUsernameHelpText")]
        public string Username { get; set; }

        [FieldDefinition(2, Label = "NotificationsDiscordSettingsAvatar", HelpText = "NotificationsDiscordSettingsAvatarHelpText", Type = FieldType.Textbox)]
        public string Avatar { get; set; }

        [FieldDefinition(3, Label = "NotificationsDiscordSettingsAuthor", Advanced = true, HelpText = "NotificationsDiscordSettingsAuthorHelpText", Type = FieldType.Textbox)]
        public string Author { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
