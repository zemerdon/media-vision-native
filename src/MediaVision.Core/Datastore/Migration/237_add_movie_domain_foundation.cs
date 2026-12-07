using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(237)]
public class add_movie_domain_foundation : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("Movies")
            .WithColumn("ImdbId").AsString().NotNullable()
            .WithColumn("TmdbId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("MetadataSource").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Title").AsString().NotNullable()
            .WithColumn("OriginalTitle").AsString().Nullable()
            .WithColumn("CleanTitle").AsString().NotNullable()
            .WithColumn("SortTitle").AsString().NotNullable()
            .WithColumn("Year").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Runtime").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Overview").AsString().Nullable()
            .WithColumn("Genres").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("Images").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("Monitored").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("Path").AsString().Nullable()
            .WithColumn("Added").AsDateTime().NotNullable()
            .WithColumn("LastInfoSync").AsDateTime().Nullable();

        Create.Index("IX_Movies_ImdbId")
            .OnTable("Movies")
            .OnColumn("ImdbId")
            .Unique();

        Create.Index("IX_Movies_TmdbId")
            .OnTable("Movies")
            .OnColumn("TmdbId");
    }
}
