using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(275)]
    public class add_library_optimizer_profiles : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Create.TableForModel("SeriesLibraryOptimizerProfiles")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("Name").AsString().NotNullable().WithDefaultValue("Preserve Quality")
                .WithColumn("Preset").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("Enabled").AsBoolean().NotNullable().WithDefaultValue(false)
                .WithColumn("Mode").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("TargetResolution").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("MinimumSavingsPercent").AsInt32().NotNullable().WithDefaultValue(10)
                .WithColumn("PreserveHdr").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("RequireEnglishAudio").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("TargetCodec").AsString().NotNullable().WithDefaultValue("hevc")
                .WithColumn("RequireValidatedPictureQuality").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("RequireHumanApprovalForReplacement").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("AllowAutomatedDownloads").AsBoolean().NotNullable().WithDefaultValue(false)
                .WithColumn("PreferredAudio").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("UncertainResults").AsInt32().NotNullable().WithDefaultValue(1);

            Create.TableForModel("MovieLibraryOptimizerProfiles")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(1)
                .WithColumn("Name").AsString().NotNullable().WithDefaultValue("Preserve Quality")
                .WithColumn("Preset").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("Enabled").AsBoolean().NotNullable().WithDefaultValue(false)
                .WithColumn("Mode").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("TargetResolution").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("MinimumSavingsPercent").AsInt32().NotNullable().WithDefaultValue(10)
                .WithColumn("PreserveHdr").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("RequireEnglishAudio").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("TargetCodec").AsString().NotNullable().WithDefaultValue("hevc")
                .WithColumn("RequireValidatedPictureQuality").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("RequireHumanApprovalForReplacement").AsBoolean().NotNullable().WithDefaultValue(true)
                .WithColumn("AllowAutomatedDownloads").AsBoolean().NotNullable().WithDefaultValue(false)
                .WithColumn("PreferredAudio").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("UncertainResults").AsInt32().NotNullable().WithDefaultValue(1);
        }
    }
}
