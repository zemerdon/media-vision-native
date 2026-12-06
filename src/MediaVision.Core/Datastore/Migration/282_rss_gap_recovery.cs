using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

// Each manager owns its recovery options and history. Tables are deliberately
// distinct so Series can never consume Movie recovery state (or vice versa).
[Migration(282)]
public class rss_gap_recovery : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieIndexerConfig")
            .AddColumn("AutoRssGapRecovery").AsBoolean().NotNullable().WithDefaultValue(false)
            .AddColumn("RssGapRecoveryMaxSearches").AsInt32().NotNullable().WithDefaultValue(5)
            .AddColumn("RssGapRecoveryCooldownMinutes").AsInt32().NotNullable().WithDefaultValue(180)
            .AddColumn("RssGapRecoveryAutoGrab").AsBoolean().NotNullable().WithDefaultValue(false);

        CreateHistory("SeriesRssGapRecoveries", "Series");
        CreateHistory("MovieRssGapRecoveries", "Movie");
    }

    private void CreateHistory(string table, string manager)
    {
        Create.Table(table)
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("IndexerId").AsInt32().NotNullable()
            .WithColumn("IndexerName").AsString(200).NotNullable()
            .WithColumn("GapStartUtc").AsDateTime().NotNullable()
            .WithColumn("GapEndUtc").AsDateTime().NotNullable()
            .WithColumn("StartedAtUtc").AsDateTime().NotNullable()
            .WithColumn("FinishedAtUtc").AsDateTime().Nullable()
            .WithColumn("Status").AsString(24).NotNullable()
            .WithColumn("Searched").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Found").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Queued").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Error").AsString(500).NotNullable().WithDefaultValue("");

        Create.Index("UX_" + manager + "RssGap_Interval")
            .OnTable(table)
            .OnColumn("IndexerId").Ascending()
            .OnColumn("GapStartUtc").Ascending()
            .OnColumn("GapEndUtc").Ascending()
            .WithOptions().Unique();
        Create.Index("IX_" + manager + "RssGap_Started")
            .OnTable(table)
            .OnColumn("StartedAtUtc").Descending();
    }
}
