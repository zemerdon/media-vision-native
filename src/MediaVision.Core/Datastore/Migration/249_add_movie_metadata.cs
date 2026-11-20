using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(249)]
public class add_movie_metadata : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieMetadata")
            .WithColumn("Enable").AsBoolean().NotNullable()
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Implementation").AsString().NotNullable()
            .WithColumn("Settings").AsString().NotNullable()
            .WithColumn("ConfigContract").AsString().NotNullable();

        Create.TableForModel("MovieMetadataFiles")
            .WithColumn("MovieId").AsInt32().NotNullable()
            .WithColumn("MovieFileId").AsInt32().NotNullable()
            .WithColumn("Consumer").AsString().NotNullable()
            .WithColumn("Type").AsInt32().NotNullable()
            .WithColumn("RelativePath").AsString().NotNullable()
            .WithColumn("Hash").AsString().Nullable()
            .WithColumn("LastUpdated").AsDateTime().NotNullable()
            .WithColumn("Added").AsDateTime().NotNullable()
            .WithColumn("Extension").AsString().NotNullable();

        Create.Index("IX_MovieMetadataFiles_MovieId")
            .OnTable("MovieMetadataFiles")
            .OnColumn("MovieId");

        Create.Index("IX_MovieMetadataFiles_MovieFileId")
            .OnTable("MovieMetadataFiles")
            .OnColumn("MovieFileId");
    }
}
