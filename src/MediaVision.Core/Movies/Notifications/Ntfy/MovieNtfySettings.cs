using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Ntfy;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.Notifications.Ntfy
{
    public class MovieNtfySettingsValidator : AbstractValidator<MovieNtfySettings>
    {
        private static readonly string[] ReservedTopics =
        {
            "announcements", "app", "docs", "settings", "stats",
            "mytopic-rw", "mytopic-ro", "mytopic-wo"
        };

        public MovieNtfySettingsValidator()
        {
            RuleFor(settings => settings.Topics).NotEmpty();
            RuleForEach(settings => settings.Topics)
                .NotEmpty()
                .Matches(@"^[a-zA-Z0-9_-]+$")
                .Must(topic => !ReservedTopics.Contains(topic, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Invalid ntfy topic");
            RuleFor(settings => settings.Priority).InclusiveBetween(1, 5);
            RuleFor(settings => settings.ServerUrl).IsValidUrl()
                .When(settings => !settings.ServerUrl.IsNullOrWhiteSpace());
            RuleFor(settings => settings.ClickUrl).IsValidUrl()
                .When(settings => !settings.ClickUrl.IsNullOrWhiteSpace());
            RuleFor(settings => settings.UserName).NotEmpty()
                .When(settings => !settings.Password.IsNullOrWhiteSpace() &&
                                  settings.AccessToken.IsNullOrWhiteSpace());
            RuleFor(settings => settings.Password).NotEmpty()
                .When(settings => !settings.UserName.IsNullOrWhiteSpace() &&
                                  settings.AccessToken.IsNullOrWhiteSpace());
        }
    }

    // These values are persisted only in Movie notification definitions.
    public class MovieNtfySettings : NotificationSettingsBase<MovieNtfySettings>
    {
        private static readonly MovieNtfySettingsValidator Validator = new();

        public MovieNtfySettings()
        {
            Topics = Array.Empty<string>();
            Tags = Array.Empty<string>();
            Priority = 3;
            Headers = new List<KeyValuePair<string, string>>();
        }

        [FieldDefinition(0, Label = "NotificationsNtfySettingsServerUrl", Type = FieldType.Url, HelpText = "NotificationsNtfySettingsServerUrlHelpText")]
        public string ServerUrl { get; set; }

        [FieldDefinition(1, Label = "NotificationsNtfySettingsAccessToken", Type = FieldType.Password, Privacy = PrivacyLevel.ApiKey, HelpText = "NotificationsNtfySettingsAccessTokenHelpText")]
        public string AccessToken { get; set; }

        [FieldDefinition(2, Label = "Username", Privacy = PrivacyLevel.UserName, HelpText = "NotificationsNtfySettingsUsernameHelpText")]
        public string UserName { get; set; }

        [FieldDefinition(3, Label = "Password", Type = FieldType.Password, Privacy = PrivacyLevel.Password, HelpText = "NotificationsNtfySettingsPasswordHelpText")]
        public string Password { get; set; }

        [FieldDefinition(4, Label = "Priority", Type = FieldType.Select, SelectOptions = typeof(NtfyPriority))]
        public int Priority { get; set; }

        [FieldDefinition(5, Label = "NotificationsNtfySettingsTopics", Type = FieldType.Tag, HelpText = "NotificationsNtfySettingsTopicsHelpText")]
        public IEnumerable<string> Topics { get; set; }

        [FieldDefinition(6, Label = "NotificationsNtfySettingsTagsEmojis", Type = FieldType.Tag, HelpText = "NotificationsNtfySettingsTagsEmojisHelpText")]
        public IEnumerable<string> Tags { get; set; }

        [FieldDefinition(7, Label = "NotificationsNtfySettingsClickUrl", Type = FieldType.Url, HelpText = "NotificationsNtfySettingsClickUrlHelpText")]
        public string ClickUrl { get; set; }

        [FieldDefinition(8, Label = "NotificationsNtfySettingsHeaders", Type = FieldType.KeyValueList, Advanced = true)]
        public IEnumerable<KeyValuePair<string, string>> Headers { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
