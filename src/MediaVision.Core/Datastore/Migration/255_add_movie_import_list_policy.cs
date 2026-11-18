using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(255)]
public class add_movie_import_list_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieImportListConfig")
            .WithColumn("CleanLibraryLevel")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Create.TableForModel("MovieImportListExclusions")
            .WithColumn("ImdbId")
            .AsString()
            .NotNullable()
            .Unique()
            .WithColumn("TmdbId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0)
            .WithColumn("Title")
            .AsString()
            .NotNullable()
            .WithDefaultValue(string.Empty)
            .WithColumn("Year")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);
    }
}
