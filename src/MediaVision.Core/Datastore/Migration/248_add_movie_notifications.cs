using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(248)]
public class add_movie_notifications : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieNotifications")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("OnGrab").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnDownload").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnUpgrade").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnRename").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnMovieAdded").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnMovieDelete").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnMovieFileDelete").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnMovieFileDeleteForUpgrade").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("OnHealthIssue").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("IncludeHealthWarnings").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnHealthRestored").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("OnApplicationUpdate").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("Settings").AsString().NotNullable()
            .WithColumn("Implementation").AsString().NotNullable()
            .WithColumn("ConfigContract").AsString().Nullable();

        Create.TableForModel("MovieNotificationStatus")
            .WithColumn("ProviderId").AsInt32().NotNullable().Unique()
            .WithColumn("InitialFailure").AsDateTime().Nullable()
            .WithColumn("MostRecentFailure").AsDateTime().Nullable()
            .WithColumn("EscalationLevel").AsInt32().NotNullable()
            .WithColumn("DisabledTill").AsDateTime().Nullable();
    }
}
