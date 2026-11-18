using System.Collections.Generic;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Notifications.Webhook;

namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhookGrabPayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
        public MovieWebhookRelease Release { get; set; }
        public string DownloadClient { get; set; }
        public string DownloadClientType { get; set; }
        public string DownloadId { get; set; }
    }

    public class MovieWebhookDownloadPayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
        public MovieWebhookFile MovieFile { get; set; }
        public MovieWebhookRelease Release { get; set; }
        public bool IsUpgrade { get; set; }
        public string DownloadClient { get; set; }
        public string DownloadClientType { get; set; }
        public string DownloadId { get; set; }
    }

    public class MovieWebhookRenamePayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
        public List<MovieWebhookRenamedFile> RenamedMovieFiles { get; set; }
    }

    public class MovieWebhookAddedPayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
    }

    public class MovieWebhookDeletePayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
        public bool DeletedFiles { get; set; }
    }

    public class MovieWebhookFileDeletePayload : WebhookPayload
    {
        public MovieWebhookMovie Movie { get; set; }
        public MovieWebhookFile MovieFile { get; set; }
        public DeleteMediaFileReason DeleteReason { get; set; }
    }
}
