using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Notifications;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Telegram
{
    public class MovieTelegramSettingsValidator : AbstractValidator<MovieTelegramSettings>
    {
        public MovieTelegramSettingsValidator()
        {
            RuleFor(settings => settings.BotToken).NotEmpty();
            RuleFor(settings => settings.ChatId).NotEmpty();
            RuleFor(settings => settings.TopicId)
                .Must(value => !value.HasValue || value > 1)
                .WithMessage("Topic ID must be greater than 1 or empty");
        }
    }

    public class MovieTelegramSettings : NotificationSettingsBase<MovieTelegramSettings>
    {
        private static readonly MovieTelegramSettingsValidator Validator = new();

        [FieldDefinition(0, Label = "NotificationsTelegramSettingsBotToken", Privacy = PrivacyLevel.ApiKey, HelpLink = "https://core.telegram.org/bots")]
        public string BotToken { get; set; }

        [FieldDefinition(1, Label = "NotificationsTelegramSettingsChatId", HelpText = "NotificationsTelegramSettingsChatIdHelpText")]
        public string ChatId { get; set; }

        [FieldDefinition(2, Label = "NotificationsTelegramSettingsTopicId", HelpText = "NotificationsTelegramSettingsTopicIdHelpText")]
        public int? TopicId { get; set; }

        [FieldDefinition(3, Label = "NotificationsTelegramSettingsSendSilently", Type = FieldType.Checkbox, HelpText = "NotificationsTelegramSettingsSendSilentlyHelpText")]
        public bool SendSilently { get; set; }

        [FieldDefinition(4, Label = "NotificationsTelegramSettingsIncludeAppName", Type = FieldType.Checkbox, HelpText = "NotificationsTelegramSettingsIncludeAppNameHelpText")]
        public bool IncludeAppNameInTitle { get; set; }

        [FieldDefinition(5, Label = "NotificationsTelegramSettingsIncludeInstanceName", Type = FieldType.Checkbox, HelpText = "NotificationsTelegramSettingsIncludeInstanceNameHelpText", Advanced = true)]
        public bool IncludeInstanceNameInTitle { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
