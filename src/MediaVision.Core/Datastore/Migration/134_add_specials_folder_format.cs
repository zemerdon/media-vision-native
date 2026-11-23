using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(134)]
    public class add_specials_folder_format : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("NamingConfig").AddColumn("SpecialsFolderFormat").AsString().Nullable();

            Update.Table("NamingConfig").Set(new { SpecialsFolderFormat = "Specials" }).AllRows();
        }
    }
}
