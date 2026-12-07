using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(244)]
public class add_movie_download_clients : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieDownloadClients")
            .WithColumn("Enable").AsBoolean().NotNullable()
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Implementation").AsString().NotNullable()
            .WithColumn("Settings").AsString().NotNullable()
            .WithColumn("ConfigContract").AsString().NotNullable()
            .WithColumn("Priority").AsInt32().NotNullable().WithDefaultValue(1)
            .WithColumn("RemoveCompletedDownloads").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("RemoveFailedDownloads").AsBoolean().NotNullable().WithDefaultValue(true);

        Create.TableForModel("MovieDownloadClientStatus")
            .WithColumn("ProviderId").AsInt32().NotNullable().Unique()
            .WithColumn("InitialFailure").AsDateTime().Nullable()
            .WithColumn("MostRecentFailure").AsDateTime().Nullable()
            .WithColumn("EscalationLevel").AsInt32().NotNullable()
            .WithColumn("DisabledTill").AsDateTime().Nullable();

        Create.TableForModel("MovieDownloadConfig")
            .WithColumn("EnableCompletedDownloadHandling").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("CopyUsingHardlinks").AsBoolean().NotNullable().WithDefaultValue(true);
    }
}
