using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(254)]
public class add_movie_quality_definitions : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieQualityDefinitions")
            .WithColumn("Quality").AsInt32().NotNullable().Unique()
            .WithColumn("Title").AsString().NotNullable().Unique();
    }
}
