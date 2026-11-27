using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(259)]
public class add_movie_extra_files : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("ImportExtraFiles")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false);

        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("ExtraFileExtensions")
            .AsString()
            .NotNullable()
            .WithDefaultValue("srt");

        Create.TableForModel("MovieExtraFiles")
            .WithColumn("MovieId").AsInt32().NotNullable()
            .WithColumn("MovieFileId").AsInt32().NotNullable()
            .WithColumn("RelativePath").AsString().NotNullable()
            .WithColumn("Added").AsDateTime().NotNullable()
            .WithColumn("LastUpdated").AsDateTime().NotNullable()
            .WithColumn("Extension").AsString().NotNullable();

        Create.Index("IX_MovieExtraFiles_MovieId")
            .OnTable("MovieExtraFiles")
            .OnColumn("MovieId");

        Create.Index("IX_MovieExtraFiles_MovieFileId")
            .OnTable("MovieExtraFiles")
            .OnColumn("MovieFileId");
    }
}
