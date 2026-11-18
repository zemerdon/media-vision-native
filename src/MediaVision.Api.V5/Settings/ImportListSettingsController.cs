using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Validation;
using MediaVision.Http;

namespace MediaVision.Api.V5.Settings;

[V5ApiController("settings/importlist")]
public class ImportListSettingsController : SettingsController<ImportListSettingsResource>
{
    public ImportListSettingsController(IConfigFileProvider configFileProvider,
        IConfigService configService)
        : base(configFileProvider, configService)
    {
        SharedValidator.RuleFor(c => c.ListSyncTag)
                       .ValidId()
                       .WithMessage("Tag must be specified")
                       .When(c => c.ListSyncLevel == ListSyncLevelType.KeepAndTag);
    }

    protected override ImportListSettingsResource ToResource(IConfigFileProvider configFile, IConfigService model)
    {
        return ImportListSettingsResourceMapper.ToResource(model);
    }
}
