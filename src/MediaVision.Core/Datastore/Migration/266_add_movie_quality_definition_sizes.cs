using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(266)]
public class add_movie_quality_definition_sizes : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Alter.Table("MovieQualityDefinitions")
            .AddColumn("MinSize").AsDouble().Nullable()
            .AddColumn("PreferredSize").AsDouble().Nullable()
            .AddColumn("MaxSize").AsDouble().Nullable();

        SetSizes(0, 1, 95, 199.9);
        SetSizes(1, 2, 95, 100);
        SetSizes(2, 2, 95, 100);
        SetSizes(3, 4, 95, 130);
        SetSizes(4, 3, 95, 125);
        SetSizes(5, 3, 95, 130);
        SetSizes(6, 4, 95, 130);
        SetSizes(7, 4, 95, 155);
        SetSizes(8, 2, 95, 100);
        SetSizes(9, 4, 95, 125);
        SetSizes(10, 4, 95, null);
        SetSizes(12, 2, 95, 100);
        SetSizes(13, 2, 95, 100);
        SetSizes(14, 3, 95, 130);
        SetSizes(15, 4, 95, 130);
        SetSizes(16, 35, 95, 199.9);
        SetSizes(17, 35, 95, null);
        SetSizes(18, 35, 95, null);
        SetSizes(19, 35, 95, null);
        SetSizes(20, 35, 95, null);
        SetSizes(21, 35, 95, null);
        SetSizes(22, 2, 95, 100);
    }

    private void SetSizes(
        int quality,
        double? minSize,
        double? preferredSize,
        double? maxSize)
    {
        Update.Table("MovieQualityDefinitions")
            .Set(new
            {
                MinSize = minSize,
                PreferredSize = preferredSize,
                MaxSize = maxSize
            })
            .Where(new { Quality = quality });
    }
}
