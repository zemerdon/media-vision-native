using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(235)]
    public class episode_foreign_id : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Episodes")
                 .AddColumn("ForeignId")
                 .AsString()
                 .Nullable();

            Execute.Sql("UPDATE \"Episodes\" SET \"ForeignId\" = CAST(\"TvdbId\" AS VARCHAR) WHERE \"TvdbId\" > 0");
        }
    }
}
