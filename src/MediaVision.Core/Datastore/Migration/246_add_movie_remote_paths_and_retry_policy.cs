using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(246)]
public class add_movie_remote_paths_and_retry_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieRemotePathMappings")
            .WithColumn("Host").AsString().NotNullable()
            .WithColumn("RemotePath").AsString().NotNullable()
            .WithColumn("LocalPath").AsString().NotNullable();

        Alter.Table("MovieDownloadConfig")
            .AddColumn("AutoRedownloadFailed")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(true);

        Alter.Table("MovieDownloadConfig")
            .AddColumn("AutoRedownloadFailedFromInteractiveSearch")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(true);
    }
}
