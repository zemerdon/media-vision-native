using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration;

[Migration(256)]
public class add_movie_delay_profiles : MediaVisionMigrationBase
{
    protected override void MainDbUpgrade()
    {
        Create.TableForModel("MovieDelayProfiles")
            .WithColumn("EnableUsenet")
            .AsBoolean()
            .NotNullable()
            .WithColumn("EnableTorrent")
            .AsBoolean()
            .NotNullable()
            .WithColumn("PreferredProtocol")
            .AsInt32()
            .NotNullable()
            .WithColumn("UsenetDelay")
            .AsInt32()
            .NotNullable()
            .WithColumn("TorrentDelay")
            .AsInt32()
            .NotNullable()
            .WithColumn("Order")
            .AsInt32()
            .NotNullable()
            .WithColumn("BypassIfHighestQuality")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(true)
            .WithColumn("BypassIfAboveCustomFormatScore")
            .AsBoolean()
            .NotNullable()
            .WithDefaultValue(false)
            .WithColumn("MinimumCustomFormatScore")
            .AsInt32()
            .Nullable()
            .WithColumn("Tags")
            .AsString()
            .NotNullable();

        Insert.IntoTable("MovieDelayProfiles").Row(new
        {
            EnableUsenet = true,
            EnableTorrent = true,
            PreferredProtocol = 1,
            UsenetDelay = 0,
            TorrentDelay = 0,
            Order = int.MaxValue,
            BypassIfHighestQuality = true,
            BypassIfAboveCustomFormatScore = false,
            MinimumCustomFormatScore = 0,
            Tags = "[]"
        });
    }
}
