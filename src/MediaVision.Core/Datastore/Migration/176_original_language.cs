using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;
using MediaVision.Core.Languages;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(176)]
    public class original_language : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Series")
                .AddColumn("OriginalLanguage").AsInt32().WithDefaultValue((int)Language.English);
        }
    }
}
