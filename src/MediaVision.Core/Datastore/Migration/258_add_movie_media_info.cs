using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(258)]
public class add_movie_media_info : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("EnableMediaInfo")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false);

        Alter.Table("MovieFiles")
            .AddColumn("MediaInfo")
            .AsString()
            .Nullable();
    }
}
