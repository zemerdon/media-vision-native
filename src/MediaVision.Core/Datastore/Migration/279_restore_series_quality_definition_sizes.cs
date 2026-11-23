using Dapper;
using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Datastore.Migration;

[Migration(279)]
public class restore_series_quality_definition_sizes : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Migration 207 moved the limits to each Series quality profile.
        // Restore a separate Series quality-definition template without
        // changing any existing profile's customized values.
        Alter.Table("QualityDefinitions")
            .AddColumn("MinSize").AsDouble().Nullable()
            .AddColumn("PreferredSize").AsDouble().Nullable()
            .AddColumn("MaxSize").AsDouble().Nullable();

        Execute.WithConnection((connection, transaction) =>
        {
            foreach (var definition in Quality.DefaultQualityDefinitions)
            {
                connection.Execute(
                    @"UPDATE ""QualityDefinitions""
                      SET ""MinSize"" = @MinSize,
                          ""PreferredSize"" = @PreferredSize,
                          ""MaxSize"" = @MaxSize
                      WHERE ""Quality"" = @Quality",
                    new
                    {
                        Quality = definition.Quality.Id,
                        definition.MinSize,
                        definition.PreferredSize,
                        definition.MaxSize
                    },
                    transaction);
            }
        });
    }
}
