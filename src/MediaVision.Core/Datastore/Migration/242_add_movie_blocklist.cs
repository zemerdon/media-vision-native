using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(242)]
public class add_movie_blocklist : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieBlocklist")
            .WithColumn("MovieId").AsInt32().NotNullable()
            .WithColumn("DownloadId").AsString().Nullable()
            .WithColumn("SourceTitle").AsString().NotNullable()
            .WithColumn("Quality").AsString().Nullable()
            .WithColumn("Date").AsDateTime().NotNullable()
            .WithColumn("PublishedDate").AsDateTime().Nullable()
            .WithColumn("Size").AsInt64().Nullable()
            .WithColumn("Protocol").AsInt32().NotNullable()
            .WithColumn("Indexer").AsString().Nullable()
            .WithColumn("Message").AsString().Nullable()
            .WithColumn("Source").AsString().Nullable()
            .WithColumn("TorrentInfoHash").AsString().Nullable()
            .WithColumn("ReleaseSource").AsInt32().NotNullable().WithDefaultValue(0);

        Create.Index("IX_MovieBlocklist_MovieId")
            .OnTable("MovieBlocklist")
            .OnColumn("MovieId");

        Create.Index("IX_MovieBlocklist_DownloadId")
            .OnTable("MovieBlocklist")
            .OnColumn("DownloadId");
    }
}
