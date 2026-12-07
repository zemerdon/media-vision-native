using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(234)]
    public class series_metadata_source : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Series")
                 .AddColumn("MetadataSource")
                 .AsInt32()
                 .NotNullable()
                 .WithDefaultValue(0);
        }
    }
}
