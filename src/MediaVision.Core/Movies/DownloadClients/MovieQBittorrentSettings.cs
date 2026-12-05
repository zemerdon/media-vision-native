using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Annotations;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Download.Clients.QBittorrent;
using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.DownloadClients
{
    public class MovieQBittorrentSettingsValidator : AbstractValidator<MovieQBittorrentSettings>
    {
        public MovieQBittorrentSettingsValidator()
        {
            RuleFor(settings => settings.Host).ValidHost();
            RuleFor(settings => settings.Port).InclusiveBetween(1, 65535);
            RuleFor(settings => settings.UrlBase).ValidUrlBase().When(settings => settings.UrlBase.IsNotNullOrWhiteSpace());

            RuleFor(settings => settings.Username)
                .Empty()
                .WithMessage("Username must be empty when using API Key.")
                .When(settings => settings.ApiKey.IsNotNullOrWhiteSpace());

            RuleFor(settings => settings.Password)
                .Empty()
                .WithMessage("Password must be empty when using API Key.")
                .When(settings => settings.ApiKey.IsNotNullOrWhiteSpace());

            RuleFor(settings => settings.Category)
                .Matches(@"^([^\\\/](\/?[^\\\/])*)?$")
                .WithMessage(@"Can not contain '\', '//', or start/end with '/'");

            RuleFor(settings => settings.ImportedCategory)
                .Matches(@"^([^\\\/](\/?[^\\\/])*)?$")
                .WithMessage(@"Can not contain '\', '//', or start/end with '/'");
        }
    }

    public class MovieQBittorrentSettings : DownloadClientSettingsBase<MovieQBittorrentSettings>
    {
        private static readonly MovieQBittorrentSettingsValidator Validator = new();

        public MovieQBittorrentSettings()
        {
            Host = "localhost";
            Port = 8080;
            Category = "media-vision-movies";
        }

        [FieldDefinition(0, Label = "Host", Type = FieldType.Textbox)]
        public string Host { get; set; }

        [FieldDefinition(1, Label = "Port", Type = FieldType.Textbox)]
        public int Port { get; set; }

        [FieldDefinition(2, Label = "UseSsl", Type = FieldType.Checkbox, HelpText = "DownloadClientQbittorrentSettingsUseSslHelpText")]
        public bool UseSsl { get; set; }

        [FieldDefinition(3, Label = "UrlBase", Type = FieldType.Textbox, Advanced = true, HelpText = "DownloadClientSettingsUrlBaseHelpText")]
        [FieldToken(TokenField.HelpText, "UrlBase", "clientName", "qBittorrent")]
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

        [FieldDefinition(8, Label = "Movie Post-Import Category", Type = FieldType.Textbox, Advanced = true, HelpText = "DownloadClientSettingsPostImportCategoryHelpText")]
        public string ImportedCategory { get; set; }

        [FieldDefinition(9, Label = "Movie Recent Priority", Type = FieldType.Select, SelectOptions = typeof(QBittorrentPriority))]
        public int RecentPriority { get; set; }

        [FieldDefinition(10, Label = "Movie Older Priority", Type = FieldType.Select, SelectOptions = typeof(QBittorrentPriority))]
        public int OlderPriority { get; set; }

        [FieldDefinition(11, Label = "DownloadClientSettingsInitialState", Type = FieldType.Select, SelectOptions = typeof(QBittorrentState), HelpText = "DownloadClientQbittorrentSettingsInitialStateHelpText")]
        public int InitialState { get; set; }

        [FieldDefinition(12, Label = "DownloadClientQbittorrentSettingsSequentialOrder", Type = FieldType.Checkbox, HelpText = "DownloadClientQbittorrentSettingsSequentialOrderHelpText")]
        public bool SequentialOrder { get; set; }

        [FieldDefinition(13, Label = "DownloadClientQbittorrentSettingsFirstAndLastFirst", Type = FieldType.Checkbox, HelpText = "DownloadClientQbittorrentSettingsFirstAndLastFirstHelpText")]
        public bool FirstAndLast { get; set; }

        [FieldDefinition(14, Label = "DownloadClientQbittorrentSettingsContentLayout", Type = FieldType.Select, SelectOptions = typeof(QBittorrentContentLayout), HelpText = "DownloadClientQbittorrentSettingsContentLayoutHelpText")]
        public int ContentLayout { get; set; }

        public override MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult(Validator.Validate(this));
        }
    }
}
