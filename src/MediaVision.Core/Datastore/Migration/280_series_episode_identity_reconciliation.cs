using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(280)]
public class series_episode_identity_reconciliation : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Series-only operational state. Movie history/settings/indexers never
        // participate. Local episode identity and file rows are not altered
        // by the migration.
        Create.Table("SeriesEpisodeIdentityLinks")
            .WithColumn("EpisodeId").AsInt32().PrimaryKey()
            .WithColumn("SeriesId").AsInt32().NotNullable()
            .WithColumn("TvdbEpisodeId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("ImdbEpisodeId").AsString(32).NotNullable().WithDefaultValue("")
            .WithColumn("PreviousForeignId").AsString().Nullable()
            .WithColumn("SeasonNumber").AsInt32().NotNullable()
            .WithColumn("EpisodeNumber").AsInt32().NotNullable()
            .WithColumn("EpisodeFileId").AsInt32().NotNullable()
            .WithColumn("Monitored").AsBoolean().NotNullable()
            .WithColumn("Evidence").AsString().NotNullable().WithDefaultValue("")
            .WithColumn("Decision").AsString(16).NotNullable().WithDefaultValue("ignored")
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();
        Create.Index("IX_SeriesEpisodeIdentityLinks_SeriesId")
            .OnTable("SeriesEpisodeIdentityLinks").OnColumn("SeriesId");

        Create.Table("SeriesEpisodeIdentityHistory")
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("EpisodeId").AsInt32().NotNullable()
            .WithColumn("SeriesId").AsInt32().NotNullable()
            .WithColumn("Action").AsString(24).NotNullable()
            .WithColumn("ImdbEpisodeId").AsString(32).NotNullable().WithDefaultValue("")
            .WithColumn("PreviousForeignId").AsString().Nullable()
            .WithColumn("SeasonNumber").AsInt32().NotNullable()
            .WithColumn("EpisodeNumber").AsInt32().NotNullable()
            .WithColumn("EpisodeFileId").AsInt32().NotNullable()
            .WithColumn("Evidence").AsString().NotNullable().WithDefaultValue("")
            .WithColumn("RecordedAtUtc").AsDateTime().NotNullable();
        Create.Index("IX_SeriesEpisodeIdentityHistory_SeriesId")
            .OnTable("SeriesEpisodeIdentityHistory").OnColumn("SeriesId");

        Create.Table("SeriesEpisodeIdentityExclusions")
            .WithColumn("SeriesId").AsInt32().PrimaryKey()
            .WithColumn("Excluded").AsBoolean().NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();
    }
}
