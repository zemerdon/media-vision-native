using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(267)]
public class add_movie_availability_and_indexer_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieIndexerConfig")
            .AddColumn("PreferIndexerFlags").AsBoolean().NotNullable().WithDefaultValue(false)
            .AddColumn("AvailabilityDelay").AsInt32().NotNullable().WithDefaultValue(0)
            .AddColumn("AllowHardcodedSubs").AsBoolean().NotNullable().WithDefaultValue(false)
            .AddColumn("WhitelistedHardcodedSubs").AsString().NotNullable().WithDefaultValue(string.Empty);

        Alter.Table("Movies")
            .AddColumn("Status").AsInt32().NotNullable().WithDefaultValue(1)
            .AddColumn("MinimumAvailability").AsInt32().NotNullable().WithDefaultValue(3)
            .AddColumn("InCinemas").AsDateTime().Nullable()
            .AddColumn("PhysicalRelease").AsDateTime().Nullable()
            .AddColumn("DigitalRelease").AsDateTime().Nullable();

        Alter.Table("MovieImportLists")
            .AddColumn("MinimumAvailability").AsInt32().NotNullable().WithDefaultValue(3);

        // Existing Media Vision Movies were previously always eligible for automatic
        // consideration. Preserve that behavior across the migration; new Movies use
        // the Radarr-compatible Released default from the model/API.
        Update.Table("Movies")
            .Set(new { MinimumAvailability = 1 })
            .AllRows();

        Update.Table("MovieImportLists")
            .Set(new { MinimumAvailability = 1 })
            .AllRows();
    }
}
