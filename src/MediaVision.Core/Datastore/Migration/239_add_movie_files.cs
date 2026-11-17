using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(239)]
public class add_movie_files : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieFiles")
            .WithColumn("MovieId").AsInt32().NotNullable()
            .WithColumn("RelativePath").AsString().NotNullable()
            .WithColumn("Size").AsInt64().NotNullable()
            .WithColumn("DateAdded").AsDateTime().NotNullable()
            .WithColumn("OriginalFilePath").AsString().Nullable()
            .WithColumn("SourceTitle").AsString().Nullable()
            .WithColumn("DownloadId").AsString().Nullable();

        Create.Index("IX_MovieFiles_MovieId")
            .OnTable("MovieFiles")
            .OnColumn("MovieId");

        Create.Index("IX_MovieFiles_DownloadId")
            .OnTable("MovieFiles")
            .OnColumn("DownloadId");
    }
}
