using MediaVision.Core.Configuration;
using MediaVision.Core.ImportLists;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Settings;

public class ImportListSettingsResource : RestResource
{
    public ListSyncLevelType ListSyncLevel { get; set; }
    public int ListSyncTag { get; set; }
}

public static class ImportListSettingsResourceMapper
{
    public static ImportListSettingsResource ToResource(IConfigService model)
    {
        return new ImportListSettingsResource
        {
            ListSyncLevel = model.ListSyncLevel,
            ListSyncTag = model.ListSyncTag,
        };
    }
}
