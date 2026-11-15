using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(257)]
public class add_movie_unmonitor_deleted_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("AutoUnmonitorPreviouslyDownloadedMovies")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false);
    }
}
