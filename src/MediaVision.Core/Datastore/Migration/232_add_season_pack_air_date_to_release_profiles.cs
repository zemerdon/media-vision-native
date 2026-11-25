using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(232)]
public class add_season_pack_air_date_to_release_profiles : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("ReleaseProfiles").AddColumn("AllowSeasonPackWithoutAllEpisodesAired").AsBoolean().WithDefaultValue(false);
    }
}
