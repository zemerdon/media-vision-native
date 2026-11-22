using MediaVision.Core.Configuration;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Settings;

public class BackupSettingsResource : RestResource
{
    public string? BackupFolder { get; set; }
    public int BackupInterval { get; set; }
    public int BackupRetention { get; set; }
}

public static class BackupSettingsResourceMapper
{
    public static BackupSettingsResource ToResource(IConfigService model)
    {
        return new BackupSettingsResource
        {
            BackupFolder = model.BackupFolder,
            BackupInterval = model.BackupInterval,
            BackupRetention = model.BackupRetention
        };
    }
}
