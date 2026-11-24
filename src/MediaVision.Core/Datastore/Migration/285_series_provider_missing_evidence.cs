using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(285)]
public class series_provider_missing_evidence : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Series-only, persisted false-positive protection. No Movie or
        // independent API operational state is read or changed.
        Create.Table("SeriesProviderMissingEvidence")
            .WithColumn("SeriesId").AsInt32().PrimaryKey()
            .WithColumn("TvdbId").AsInt32().NotNullable()
            .WithColumn("ImdbId").AsString(32).NotNullable()
            .WithColumn("FirstObservedUtcTicks").AsInt64().NotNullable()
            .WithColumn("LastObservedUtcTicks").AsInt64().NotNullable()
            .WithColumn("Observations").AsInt32().NotNullable();
    }
}
