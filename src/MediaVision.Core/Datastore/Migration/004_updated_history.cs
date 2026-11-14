using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(4)]
    public class updated_history : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Delete.Table("History");

            Create.TableForModel("History")
                  .WithColumn("EpisodeId").AsInt32()
                  .WithColumn("SeriesId").AsInt32()
                  .WithColumn("SourceTitle").AsString()
                  .WithColumn("Date").AsDateTime()
                  .WithColumn("Quality").AsString()
                  .WithColumn("Data").AsString();
        }
    }
}
