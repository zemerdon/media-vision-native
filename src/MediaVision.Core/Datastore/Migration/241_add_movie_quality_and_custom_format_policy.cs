using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(241)]
public class add_movie_quality_and_custom_format_policy : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieCustomFormats")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Specifications").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("IncludeCustomFormatWhenRenaming").AsBoolean().NotNullable().WithDefaultValue(false);

        Create.TableForModel("MovieQualityProfiles")
            .WithColumn("Name").AsString().NotNullable().Unique()
            .WithColumn("Cutoff").AsInt32().NotNullable()
            .WithColumn("Items").AsString().NotNullable()
            .WithColumn("UpgradeAllowed").AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("FormatItems").AsString().NotNullable().WithDefaultValue("[]")
            .WithColumn("MinFormatScore").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("CutoffFormatScore").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("MinUpgradeFormatScore").AsInt32().NotNullable().WithDefaultValue(1);

        Create.TableForModel("MovieQualityConfig")
            .WithColumn("DownloadPropersAndRepacks")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Alter.Table("Movies")
            .AddColumn("QualityProfileId")
            .AsInt32()
            .NotNullable()
            .WithDefaultValue(0);

        Create.Index("IX_Movies_QualityProfileId")
            .OnTable("Movies")
            .OnColumn("QualityProfileId");

        Alter.Table("MovieFiles")
            .AddColumn("Quality")
            .AsString()
            .Nullable();

        Alter.Table("MovieFiles")
            .AddColumn("CustomFormatIds")
            .AsString()
            .NotNullable()
            .WithDefaultValue("[]");
    }
}
