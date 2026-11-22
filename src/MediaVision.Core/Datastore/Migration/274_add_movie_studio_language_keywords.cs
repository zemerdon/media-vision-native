using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(274)]
public class add_movie_studio_language_keywords : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("Movies")
            .AddColumn("Studio").AsString().Nullable()
            .AddColumn("OriginalLanguage").AsString().Nullable()
            .AddColumn("Keywords").AsString().NotNullable().WithDefaultValue("[]");
    }
}
