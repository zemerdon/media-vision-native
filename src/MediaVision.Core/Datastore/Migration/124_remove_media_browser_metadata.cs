using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(124)]
    public class remove_media_browser_metadata : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Delete.FromTable("Metadata").Row(new { Implementation = "MediaBrowserMetadata" });
            Delete.FromTable("MetadataFiles").Row(new { Consumer = "MediaBrowserMetadata" });
        }
    }
}
