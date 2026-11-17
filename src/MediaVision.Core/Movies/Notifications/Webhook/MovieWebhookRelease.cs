using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhookRelease
    {
        public MovieWebhookRelease()
        {
            CustomFormats = new List<string>();
        }

        public MovieWebhookRelease(RemoteMovie remoteMovie)
        {
            var quality = remoteMovie?.ParsedMovieInfo?.Quality;
            var release = remoteMovie?.Release;

            Quality = quality?.Quality?.Name;
            QualityVersion = quality?.Revision.Version ?? 0;
            ReleaseGroup = remoteMovie?.ParsedMovieInfo?.ReleaseGroup;
            ReleaseTitle = release?.Title;
            Indexer = release?.Indexer;
            Size = release?.Size ?? 0;
            CustomFormats = remoteMovie?.CustomFormats?
                                .Select(format => format.Name)
                                .ToList() ??
                            new List<string>();
            CustomFormatScore = remoteMovie?.CustomFormatScore ?? 0;
        }

        public string Quality { get; set; }
        public int QualityVersion { get; set; }
        public string ReleaseGroup { get; set; }
        public string ReleaseTitle { get; set; }
        public string Indexer { get; set; }
        public long Size { get; set; }
        public List<string> CustomFormats { get; set; }
        public int CustomFormatScore { get; set; }
    }
}
