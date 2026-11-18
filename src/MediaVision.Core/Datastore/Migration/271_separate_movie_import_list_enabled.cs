using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(271)]
public class separate_movie_import_list_enabled : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieImportLists")
            .AddColumn("Enabled")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false);

        Execute.Sql(
            @"UPDATE ""MovieImportLists""
              SET ""Enabled"" = ""EnableAutomaticAdd""");
    }
}
