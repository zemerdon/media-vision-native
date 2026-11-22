using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(262)]
public class add_movie_file_edition : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.Column("Edition")
              .OnTable("MovieFiles")
              .AsString()
              .Nullable();
    }
}
