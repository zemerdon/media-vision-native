using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(263)]
public class add_movie_file_release_group : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.Column("ReleaseGroup")
              .OnTable("MovieFiles")
              .AsString()
              .Nullable();
    }
}
