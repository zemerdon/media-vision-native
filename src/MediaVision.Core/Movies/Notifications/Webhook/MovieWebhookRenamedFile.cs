using MediaVision.Core.MediaFiles;

namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhookRenamedFile
    {
        public MovieWebhookRenamedFile()
        {
        }

        public MovieWebhookRenamedFile(RenamedMovieFile file)
        {
            PreviousPath = file.PreviousPath;
            PreviousRelativePath = file.PreviousRelativePath;
            MovieFile = new MovieWebhookFile(file.MovieFile);
        }

        public string PreviousPath { get; set; }
        public string PreviousRelativePath { get; set; }
        public MovieWebhookFile MovieFile { get; set; }
    }
}
