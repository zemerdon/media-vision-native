namespace MediaVision.Core.Movies.Notifications.Webhook
{
    public class MovieWebhookMovie
    {
        public MovieWebhookMovie()
        {
        }

        public MovieWebhookMovie(Movie movie)
        {
            Id = movie.Id;
            Title = movie.Title;
            OriginalTitle = movie.OriginalTitle;
            Year = movie.Year;
            ImdbId = movie.ImdbId;
            TmdbId = movie.TmdbId;
            Path = movie.Path;
        }

        public int Id { get; set; }
        public string Title { get; set; }
        public string OriginalTitle { get; set; }
        public int Year { get; set; }
        public string ImdbId { get; set; }
        public int TmdbId { get; set; }
        public string Path { get; set; }
    }
}
