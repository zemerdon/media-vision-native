using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.Annotations;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Email;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Email
{
    public class MovieEmailSettingsValidator : AbstractValidator<MovieEmailSettings>
    {
        public MovieEmailSettingsValidator()
        {
            RuleFor(settings => settings.Server).NotEmpty();
            RuleFor(settings => settings.Port).InclusiveBetween(1, 65535);
            RuleFor(settings => settings.From).NotEmpty().EmailAddress();
            RuleForEach(settings => settings.To).EmailAddress();
            RuleForEach(settings => settings.Cc).EmailAddress();
            RuleForEach(settings => settings.Bcc).EmailAddress();
            RuleFor(settings => settings)
                .Must(settings => (settings.To?.Any() ?? false) ||
                                  (settings.Cc?.Any() ?? false) ||
                                  (settings.Bcc?.Any() ?? false))
                .WithMessage("At least one email recipient is required");
        }
    }

    public class MovieEmailSettings : NotificationSettingsBase<MovieEmailSettings>
    {
        private static readonly MovieEmailSettingsValidator Validator = new();

        public MovieEmailSettings()
        {
            Port = 587;
            To = Array.Empty<string>();
            Cc = Array.Empty<string>();
            Bcc = Array.Empty<string>();
        }

        [FieldDefinition(0, Label = "NotificationsEmailSettingsServer", HelpText = "NotificationsEmailSettingsServerHelpText")]
        public string Server { get; set; }

        [FieldDefinition(1, Label = "Port")]
        public int Port { get; set; }

        [FieldDefinition(2, Label = "NotificationsEmailSettingsUseEncryption", HelpText = "NotificationsEmailSettingsUseEncryptionHelpText", Type = FieldType.Select, SelectOptions = typeof(EmailEncryptionType))]
        public int UseEncryption { get; set; }

        [FieldDefinition(3, Label = "Username", Privacy = PrivacyLevel.UserName)]
        public string Username { get; set; }

        [FieldDefinition(4, Label = "Password", Type = FieldType.Password, Privacy = PrivacyLevel.Password)]
        public string Password { get; set; }

        [FieldDefinition(5, Label = "NotificationsEmailSettingsFromAddress")]
        public string From { get; set; }

        [FieldDefinition(6, Label = "NotificationsEmailSettingsRecipientAddress", HelpText = "NotificationsEmailSettingsRecipientAddressHelpText")]
        public IEnumerable<string> To { get; set; }

        [FieldDefinition(7, Label = "NotificationsEmailSettingsCcAddress", HelpText = "NotificationsEmailSettingsCcAddressHelpText", Advanced = true)]
        public IEnumerable<string> Cc { get; set; }

        [FieldDefinition(8, Label = "NotificationsEmailSettingsBccAddress", HelpText = "NotificationsEmailSettingsBccAddressHelpText", Advanced = true)]
        public IEnumerable<string> Bcc { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
