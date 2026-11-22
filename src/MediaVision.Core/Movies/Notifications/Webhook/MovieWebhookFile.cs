using System.Collections.Generic;
using MediaVision.Core.MediaFiles;

namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhookFile
    {
        public MovieWebhookFile()
        {
            CustomFormatIds = new List<int>();
        }

        public MovieWebhookFile(MovieFile file)
        {
            Id = file.Id;
            RelativePath = file.RelativePath;
            Path = file.Path;
            Size = file.Size;
            Quality = file.Quality?.Quality?.Name;
            ReleaseGroup = file.ReleaseGroup;
            CustomFormatIds = file.CustomFormatIds ?? new List<int>();
        }

        public int Id { get; set; }
        public string RelativePath { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public string Quality { get; set; }
        public string ReleaseGroup { get; set; }
        public List<int> CustomFormatIds { get; set; }
    }
}
