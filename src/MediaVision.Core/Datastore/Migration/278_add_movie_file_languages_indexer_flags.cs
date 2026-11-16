using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(278)]
public class add_movie_file_languages_indexer_flags : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Older MovieFiles do not contain reliable language or indexer
        // flags. Preserve them as unknown; never infer historical flags.
        Alter.Table("MovieFiles")
            .AddColumn("Languages").AsString().NotNullable().WithDefaultValue("[]")
            .AddColumn("IndexerFlags").AsInt32().NotNullable().WithDefaultValue(0);
    }
}
