using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(284)]
public class series_metadata_title_review_queue : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Series-only state. Keep failed/uncertain bulk conversions across
        // browser refresh, Core restart, and independent API restarts.
        Create.Table("SeriesMetadataTitleReviewQueue")
            .WithColumn("SeriesId").AsInt32().NotNullable()
            .WithColumn("TargetSource").AsInt32().NotNullable()
            .WithColumn("Status").AsString(24).NotNullable()
            .WithColumn("Reason").AsString(1500).NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();

        // Durable operator-approved Series-to-Series provider identity
        // reconciliation, independent of the conversion's current owner.
        // Never override the IMDb/TVDb IDs on actual Series automatically.
        Create.Table("SeriesMetadataTitleVerifiedMappings")
            .WithColumn("SeriesId").AsInt32().PrimaryKey()
            .WithColumn("ImdbId").AsString(32).NotNullable()
            .WithColumn("TvdbId").AsInt32().NotNullable()
            .WithColumn("LocalTitle").AsString(300).NotNullable()
            .WithColumn("ImdbTitle").AsString(300).NotNullable()
            .WithColumn("TvdbTitle").AsString(300).NotNullable()
            .WithColumn("ImdbYear").AsInt32().NotNullable()
            .WithColumn("TvdbYear").AsInt32().NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();

        Create.Index("UX_SeriesMetadataTitleVerifiedMappings_TvdbId")
            .OnTable("SeriesMetadataTitleVerifiedMappings")
            .OnColumn("TvdbId").Ascending().WithOptions().Unique();

        Create.Index("UX_SeriesMetadataTitleReviewQueue_SeriesSource")
            .OnTable("SeriesMetadataTitleReviewQueue")
            .OnColumn("SeriesId").Ascending()
            .OnColumn("TargetSource").Ascending()
            .WithOptions().Unique();
    }
}
