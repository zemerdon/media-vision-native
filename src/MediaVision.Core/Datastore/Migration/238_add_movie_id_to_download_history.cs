using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(238)]
public class add_movie_id_to_download_history : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("DownloadHistory")
            .AddColumn("MovieId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Create.Index("IX_DownloadHistory_MovieId")
            .OnTable("DownloadHistory")
            .OnColumn("MovieId");
    }
}
