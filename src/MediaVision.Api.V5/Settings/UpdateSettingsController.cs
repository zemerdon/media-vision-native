using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Core.Update;
using MediaVision.Http;

namespace MediaVision.Api.V5.Settings;

[V5ApiController("settings/update")]
public class UpdateSettingsController : SettingsController<UpdateSettingsResource>
{
    private readonly IMediaVisionReleaseChannelMapper _channelMapper;

    public UpdateSettingsController(
        IConfigFileProvider configFileProvider,
        IConfigService configService,
        IMediaVisionReleaseChannelMapper channelMapper)
        : base(configFileProvider, configService)
    {
        _channelMapper = channelMapper;

        SharedValidator.RuleFor(c => c.Branch)
            .NotEmpty()
            .WithMessage("Update channel is required.")
            .Matches("^[a-z][a-z0-9-]*$")
            .WithMessage("Update channel must use lowercase letters, numbers, or hyphens.");
    }

    protected override UpdateSettingsResource ToResource(
        IConfigFileProvider configFile,
        IConfigService model)
    {
        var resource = UpdateSettingsResourceMapper.ToResource(configFile);
        resource.Branch = _channelMapper.GetChannel(resource.Branch);

        return resource;
    }
}
