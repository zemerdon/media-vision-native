using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(277)]
public class add_movie_quality_profile_language : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieQualityProfiles")
            .AddColumn("LanguageId").AsInt32().NotNullable().WithDefaultValue(-1);
    }
}
