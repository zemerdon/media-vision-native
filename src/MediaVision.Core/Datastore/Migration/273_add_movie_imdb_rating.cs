using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(273)]
public class add_movie_imdb_rating : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("Movies")
            .AddColumn("ImdbRating").AsDouble().Nullable()
            .AddColumn("ImdbVotes").AsInt64().Nullable();
    }
}
