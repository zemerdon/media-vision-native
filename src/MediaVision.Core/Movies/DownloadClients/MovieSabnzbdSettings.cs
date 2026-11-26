using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Download.Clients.Sabnzbd;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.DownloadClients
{
    public class MovieSabnzbdSettingsValidator : AbstractValidator<MovieSabnzbdSettings>
    {
        public MovieSabnzbdSettingsValidator()
        {
            RuleFor(settings => settings.Host).ValidHost();
            RuleFor(settings => settings.Port).InclusiveBetween(1, 65535);
            RuleFor(settings => settings.UrlBase).ValidUrlBase().When(settings => settings.UrlBase.IsNotNullOrWhiteSpace());

            RuleFor(settings => settings.ApiKey)
                .NotEmpty()
                .WithMessage("API Key is required when username/password are not configured")
                .When(settings => string.IsNullOrWhiteSpace(settings.Username));

            RuleFor(settings => settings.Username)
                .NotEmpty()
                .WithMessage("Username is required when API key is not configured")
                .When(settings => string.IsNullOrWhiteSpace(settings.ApiKey));

            RuleFor(settings => settings.Password)
                .NotEmpty()
                .WithMessage("Password is required when API key is not configured")
                .When(settings => string.IsNullOrWhiteSpace(settings.ApiKey));

            RuleFor(settings => settings.Category)
                .NotEmpty()
                .WithMessage("A Movie category is recommended")
                .AsWarning();
        }
    }

    public class MovieSabnzbdSettings : DownloadClientSettingsBase<MovieSabnzbdSettings>
    {
        private static readonly MovieSabnzbdSettingsValidator Validator = new();

        public MovieSabnzbdSettings()
        {
            Host = "localhost";
            Port = 8080;
            Category = "media-vision-movies";
            RecentPriority = (int)SabnzbdPriority.Default;
            OlderPriority = (int)SabnzbdPriority.Default;
        }

        [FieldDefinition(0, Label = "Host", Type = FieldType.Textbox)]
        public string Host { get; set; }

        [FieldDefinition(1, Label = "Port", Type = FieldType.Textbox)]
        public int Port { get; set; }

        [FieldDefinition(2, Label = "UseSsl", Type = FieldType.Checkbox, HelpText = "DownloadClientSettingsUseSslHelpText")]
        [FieldToken(TokenField.HelpText, "UseSsl", "clientName", "Sabnzbd")]
        public bool UseSsl { get; set; }

        [FieldDefinition(3, Label = "UrlBase", Type = FieldType.Textbox, Advanced = true, HelpText = "DownloadClientSettingsUrlBaseHelpText")]
        [FieldToken(TokenField.HelpText, "UrlBase", "clientName", "Sabnzbd")]
        [FieldToken(TokenField.HelpText, "UrlBase", "url", "http://[host]:[port]/[urlBase]/api")]
        public string UrlBase { get; set; }

        [FieldDefinition(4, Label = "ApiKey", Type = FieldType.Textbox, Privacy = PrivacyLevel.ApiKey)]
        public string ApiKey { get; set; }

        [FieldDefinition(5, Label = "Username", Type = FieldType.Textbox, Privacy = PrivacyLevel.UserName)]
        public string Username { get; set; }

        [FieldDefinition(6, Label = "Password", Type = FieldType.Password, Privacy = PrivacyLevel.Password)]
        public string Password { get; set; }

        [FieldDefinition(7, Label = "Movie Category", Type = FieldType.Textbox, HelpText = "DownloadClientSettingsCategoryHelpText")]
        public string Category { get; set; }

        [FieldDefinition(8, Label = "Movie Recent Priority", Type = FieldType.Select, SelectOptions = typeof(SabnzbdPriority))]
        public int RecentPriority { get; set; }

        [FieldDefinition(9, Label = "Movie Older Priority", Type = FieldType.Select, SelectOptions = typeof(SabnzbdPriority))]
        public int OlderPriority { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
