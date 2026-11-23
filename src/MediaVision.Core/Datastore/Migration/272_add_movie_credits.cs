using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(272)]
public class add_movie_credits : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieCredits")
            .WithColumn("MovieId").AsInt32().NotNullable()
            .WithColumn("PersonImdbId").AsString().NotNullable()
            .WithColumn("PersonName").AsString().NotNullable()
            .WithColumn("Category").AsString().Nullable()
            .WithColumn("Department").AsString().Nullable()
            .WithColumn("Job").AsString().Nullable()
            .WithColumn("Character").AsString().Nullable()
            .WithColumn("Order").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Type").AsInt32().NotNullable();

        Create.Index()
            .OnTable("MovieCredits")
            .OnColumn("MovieId");
    }
}
