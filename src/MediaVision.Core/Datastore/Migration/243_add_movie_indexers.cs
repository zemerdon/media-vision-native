using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(243)]
public class add_movie_indexers : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieIndexers")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Implementation").AsString().NotNullable()
            .WithColumn("Settings").AsString().Nullable()
            .WithColumn("ConfigContract").AsString().Nullable()
            .WithColumn("EnableRss").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("EnableAutomaticSearch").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("EnableInteractiveSearch").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("Priority").AsInt32().NotNullable().WithDefaultValue(25)
            .WithColumn("Tags").AsString().Nullable()
            .WithColumn("DownloadClientId").AsInt32().NotNullable().WithDefaultValue(0);

        Create.TableForModel("MovieIndexerStatus")
            .WithColumn("ProviderId").AsInt32().NotNullable().Unique()
            .WithColumn("InitialFailure").AsDateTime().Nullable()
            .WithColumn("MostRecentFailure").AsDateTime().Nullable()
            .WithColumn("EscalationLevel").AsInt32().NotNullable()
            .WithColumn("DisabledTill").AsDateTime().Nullable()
            .WithColumn("LastRssSyncReleaseInfo").AsString().Nullable();
    }
}
