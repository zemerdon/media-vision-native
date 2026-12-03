using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(100)]
    public class add_scene_season_number : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("SceneMappings").AlterColumn("SeasonNumber").AsInt32().Nullable();
            Alter.Table("SceneMappings").AddColumn("SceneSeasonNumber").AsInt32().Nullable();
        }
    }
}
