using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(231)]
public class add_tag_existing_to_importlists : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("ImportLists").AddColumn("TagExisting").AsBoolean().WithDefaultValue(false);
    }
}
