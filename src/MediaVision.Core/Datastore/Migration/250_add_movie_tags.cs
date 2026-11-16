using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(250)]
public class add_movie_tags : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieTags")
            .WithColumn("Label").AsString().NotNullable().Unique();

        Alter.Table("Movies")
            .AddColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");

        Alter.Table("MovieDownloadClients")
            .AddColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");

        Alter.Table("MovieImportLists")
            .AddColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");

        Alter.Table("MovieNotifications")
            .AddColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");

        // MovieIndexers.Tags was introduced before Movie-owned tags existed.
        // Never reinterpret legacy/global Series tag IDs as Movie tag IDs.
        Update.Table("MovieIndexers")
            .Set(new { Tags = "[]" })
            .AllRows();
    }
}
