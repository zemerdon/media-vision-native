using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(253)]
public class add_movie_media_management_config : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieMediaManagementConfig")
            .WithColumn("CreateEmptyMovieFolders").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("DeleteEmptyFolders").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("SkipFreeSpaceCheckWhenImporting").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("MinimumFreeSpaceWhenImporting").AsInt32().NotNullable().WithDefaultValue(100)
            .WithColumn("RescanAfterRefresh").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("RecycleBin").AsString().NotNullable().WithDefaultValue(string.Empty)
            .WithColumn("RecycleBinCleanupDays").AsInt32().NotNullable().WithDefaultValue(7)
            .WithColumn("SetPermissionsLinux").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("ChmodFolder").AsString().NotNullable().WithDefaultValue("755")
            .WithColumn("ChownGroup").AsString().NotNullable().WithDefaultValue(string.Empty);
    }
}
