using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(247)]
public class add_movie_import_lists : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieImportLists")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Implementation").AsString().NotNullable()
            .WithColumn("Settings").AsString().Nullable()
            .WithColumn("ConfigContract").AsString().Nullable()
            .WithColumn("EnableAutomaticAdd").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("SearchOnAdd").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("Monitored").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("QualityProfileId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("RootFolderId").AsInt32().NotNullable().WithDefaultValue(0);

        Create.TableForModel("MovieImportListStatus")
            .WithColumn("ProviderId").AsInt32().NotNullable().Unique()
            .WithColumn("InitialFailure").AsDateTime().Nullable()
            .WithColumn("MostRecentFailure").AsDateTime().Nullable()
            .WithColumn("EscalationLevel").AsInt32().NotNullable()
            .WithColumn("DisabledTill").AsDateTime().Nullable()
            .WithColumn("LastInfoSync").AsDateTime().Nullable()
            .WithColumn("HasRemovedItemSinceLastSync").AsBoolean().NotNullable().WithDefaultValue(false);

        Create.TableForModel("MovieImportListItems")
            .WithColumn("MovieImportListId").AsInt32().NotNullable()
            .WithColumn("Title").AsString().Nullable()
            .WithColumn("Year").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("TmdbId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("ImdbId").AsString().Nullable()
            .WithColumn("ReleaseDate").AsDateTime().Nullable();

        Create.Index("IX_MovieImportListItems_ListId")
            .OnTable("MovieImportListItems")
            .OnColumn("MovieImportListId");
    }
}
