using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(283)]
public class series_tvdb_airdate_fallback_history : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        // Series-owned Core operational/audit data only. Never use the
        // independent API database or the Movies manager.
        Create.Table("SeriesTvdbAirDateFallbackHistory")
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("SeriesId").AsInt32().NotNullable()
            .WithColumn("EpisodeId").AsInt32().NotNullable()
            .WithColumn("SeasonNumber").AsInt32().NotNullable()
            .WithColumn("EpisodeNumber").AsInt32().NotNullable()
            .WithColumn("ImdbId").AsString(32).NotNullable()
            .WithColumn("ImdbEpisodeId").AsString(32).NotNullable()
            .WithColumn("TvdbId").AsInt32().NotNullable()
            .WithColumn("TvdbEpisodeId").AsInt32().NotNullable()
            .WithColumn("AirDate").AsString(10).NotNullable()
            .WithColumn("AirDateUtc").AsDateTime().NotNullable()
            .WithColumn("Decision").AsString(20).NotNullable()
            .WithColumn("UpdatedAtUtc").AsDateTime().NotNullable();

        Create.Index("IX_SeriesTvdbAirDateFallbackHistory_SeriesEpisode")
            .OnTable("SeriesTvdbAirDateFallbackHistory")
            .OnColumn("SeriesId").Ascending()
            .OnColumn("EpisodeId").Ascending();
    }
}
