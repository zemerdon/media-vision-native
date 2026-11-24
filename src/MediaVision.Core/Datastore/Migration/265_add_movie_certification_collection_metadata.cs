using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(265)]
public class add_movie_certification_collection_metadata : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieMetadataConfig")
            .WithColumn("CertificationCountry")
            .AsString()
            .NotNullable()
            .WithDefaultValue("US");

        Alter.Table("Movies")
            .AddColumn("Certification")
            .AsString()
            .Nullable();

        Alter.Table("Movies")
            .AddColumn("CollectionTitle")
            .AsString()
            .Nullable();

        Alter.Table("Movies")
            .AddColumn("CollectionTmdbId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);
    }
}
