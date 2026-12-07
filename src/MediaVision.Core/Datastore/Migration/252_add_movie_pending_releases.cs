using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(252)]
public class add_movie_pending_releases : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MoviePendingReleases")
            .WithColumn("MovieId").AsInt32().NotNullable().Indexed()
            .WithColumn("Added").AsDateTime().NotNullable()
            .WithColumn("Release").AsString().NotNullable()
            .WithColumn("Reason").AsInt32().NotNullable();
    }
}
