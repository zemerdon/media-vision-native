using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(260)]
public class add_movie_script_import : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("UseScriptImport")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false);

        Alter.Table("MovieMediaManagementConfig")
            .AddColumn("ScriptImportPath")
            .AsString()
            .NotNullable()
            .WithDefaultValue(string.Empty);
    }
}
