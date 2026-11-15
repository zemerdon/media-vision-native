using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(268)]
public class add_movie_release_profiles : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieReleaseProfiles")
            .WithColumn("Name").AsString().Nullable()
            .WithColumn("Enabled").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("Required").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("Ignored").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("IndexerId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Tags").AsString().NotNullable().WithDefaultValue("[]");
    }
}
