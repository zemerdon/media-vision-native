using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(281)]
public class series_episode_reconciliation_bulk : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Series manager only; no Movie tables, media files, or updates to
        // existing TVDB/IMDb IDs. Jobs survive application restarts.
        Create.Table("SeriesEpisodeReconciliationRuns")
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("Phase").AsString(16).NotNullable()
            .WithColumn("Status").AsString(16).NotNullable()
            .WithColumn("StopRequested").AsBoolean().NotNullable()
            .WithColumn("CreatedAtUtc").AsDateTime().NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable()
            .WithColumn("FinishedAtUtc").AsDateTime().Nullable()
            .WithColumn("Error").AsString(1500).NotNullable().WithDefaultValue("");

        Create.Table("SeriesEpisodeReconciliationItems")
            .WithColumn("RunId").AsInt32().NotNullable()
            .WithColumn("SeriesId").AsInt32().NotNullable()
            .WithColumn("Title").AsString(500).NotNullable()
            .WithColumn("Status").AsString(24).NotNullable()
            .WithColumn("LegacyEpisodes").AsInt32().NotNullable()
            .WithColumn("Verified").AsInt32().NotNullable()
            .WithColumn("Review").AsInt32().NotNullable()
            .WithColumn("Unmatched").AsInt32().NotNullable()
            .WithColumn("Excluded").AsInt32().NotNullable()
            .WithColumn("Applied").AsInt32().NotNullable()
            .WithColumn("VerificationToken").AsString(128).NotNullable()
            .WithColumn("Reason").AsString(1500).NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();

        // SQLite cannot add a PRIMARY KEY using ALTER TABLE after CREATE.
        // The unique compound index enforces the same one-row-per-Series/run
        // identity on SQLite and PostgreSQL without destructive table rebuilds.
        Create.Index("UX_SeriesEpisodeReconciliationItems_RunSeries")
            .OnTable("SeriesEpisodeReconciliationItems")
            .OnColumn("RunId").Ascending()
            .OnColumn("SeriesId").Ascending()
            .WithOptions().Unique();
        Create.Index("IX_SeriesEpisodeReconciliationItems_RunStatus")
            .OnTable("SeriesEpisodeReconciliationItems")
            .OnColumn("RunId").Ascending()
            .OnColumn("Status").Ascending();
    }
}
