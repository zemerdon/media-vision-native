using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(269)]
public class add_movie_auto_tagging : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieAutoTagging")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Specifications").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("RemoveTagsAutomatically").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");
    }
}
