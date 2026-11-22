using MediaVision.Core.Datastore;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Qualities
{
    public class MovieQualityConfig : ModelBase
    {
        public static MovieQualityConfig Default => new MovieQualityConfig
        {
            DownloadPropersAndRepacks = ProperDownloadTypes.PreferAndUpgrade
        };

        public ProperDownloadTypes DownloadPropersAndRepacks { get; set; }
    }
}
