using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(251)]
public class add_movie_indexer_config : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieIndexerConfig")
            .WithColumn("MinimumAge").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Retention").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("MaximumSize").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("RssSyncInterval").AsInt32().NotNullable().WithDefaultValue(15);
    }
}
