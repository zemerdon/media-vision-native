using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(240)]
public class add_movie_root_and_naming_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieRootFolders")
            .WithColumn("Path")
            .AsString()
            .NotNullable()
            .Unique();

        Create.TableForModel("MovieNamingConfig")
            .WithColumn("RenameMovies").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("ReplaceIllegalCharacters").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("ColonReplacementFormat").AsInt32().NotNullable().WithDefaultValue(4)
            .WithColumn("CustomColonReplacementFormat").AsString().NotNullable().WithDefaultValue(string.Empty)
            .WithColumn("StandardMovieFormat").AsString().NotNullable().WithDefaultValue("{Movie Title} ({Release Year}) {Quality Full}")
            .WithColumn("MovieFolderFormat").AsString().NotNullable().WithDefaultValue("{Movie Title} ({Release Year})");

        Alter.Table("Movies")
            .AddColumn("RootFolderId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Create.Index("IX_Movies_RootFolderId")
            .OnTable("Movies")
            .OnColumn("RootFolderId");
    }
}
