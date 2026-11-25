using MediaVision.Core.Configuration;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Settings;

public class UpdateSettingsResource : RestResource
{
    public string? Branch { get; set; }
    public bool UpdateAutomatically { get; set; }
}

public static class UpdateSettingsResourceMapper
{
    public static UpdateSettingsResource ToResource(IConfigFileProvider config)
    {
        return new UpdateSettingsResource
        {
            Branch = config.Branch,
            UpdateAutomatically = config.UpdateAutomatically
        };
    }
}
