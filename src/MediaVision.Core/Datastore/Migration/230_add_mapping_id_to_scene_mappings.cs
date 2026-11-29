using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(230)]
    public class add_mapping_id_to_scene_mappings : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("SceneMappings")
                 .AddColumn("MappingId").AsString().Nullable();
        }
    }
}
