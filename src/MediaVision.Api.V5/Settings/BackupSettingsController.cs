using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Core.Validation.Paths;
using MediaVision.Http;

namespace MediaVision.Api.V5.Settings;

[V5ApiController("settings/backup")]
public class BackupSettingsController : SettingsController<BackupSettingsResource>
{
    public BackupSettingsController(
        IConfigFileProvider configFileProvider,
        IConfigService configService)
        : base(configFileProvider, configService)
    {
        SharedValidator.RuleFor(c => c.BackupFolder)
            .IsValidPath()
            .When(c => !string.IsNullOrWhiteSpace(c.BackupFolder) &&
                       Path.IsPathRooted(c.BackupFolder));
        SharedValidator.RuleFor(c => c.BackupInterval).InclusiveBetween(1, 7);
        SharedValidator.RuleFor(c => c.BackupRetention).InclusiveBetween(1, 90);
    }

    protected override BackupSettingsResource ToResource(
        IConfigFileProvider configFile,
        IConfigService model)
    {
        return BackupSettingsResourceMapper.ToResource(model);
    }
}
