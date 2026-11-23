using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(264)]
public class add_movie_alternate_titles : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("Movies")
             .AddColumn("AlternateTitles")
             .AsString()
             .NotNullable()
             .WithDefaultValue("[]");
    }
}
