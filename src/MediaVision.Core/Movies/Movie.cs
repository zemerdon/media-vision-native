using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.MetadataSource;

namespace MediaVision.Core.Movies
{
    public class Movie : ModelBase
    {
        public Movie()
        {
            Genres = new List<string>();
            Keywords = new List<string>();
            Images = new List<MediaCover.MediaCover>();
            AlternateTitles = new List<MovieAlternateTitle>();
            Tags = new HashSet<int>();
            MinimumAvailability = MovieStatusType.Released;
            Status = MovieStatusType.Announced;
        }

        public string ImdbId { get; set; }
        public int TmdbId { get; set; }
        public MovieMetadataSource MetadataSource { get; set; }
        public string Title { get; set; }
        public string OriginalTitle { get; set; }
        public string CleanTitle { get; set; }
        public string SortTitle { get; set; }
        public int Year { get; set; }
        public int Runtime { get; set; }
        public string Overview { get; set; }
        public string Studio { get; set; }
        public string OriginalLanguage { get; set; }
        public List<string> Keywords { get; set; }
        public string Certification { get; set; }
        public double? ImdbRating { get; set; }
        public long? ImdbVotes { get; set; }
        public string CollectionTitle { get; set; }
        public int CollectionTmdbId { get; set; }
        public int CollectionId { get; set; }
        public MovieStatusType Status { get; set; }
        public MovieStatusType MinimumAvailability { get; set; }
        public DateTime? InCinemas { get; set; }
        public DateTime? PhysicalRelease { get; set; }
        public DateTime? DigitalRelease { get; set; }
        public List<string> Genres { get; set; }
        public List<MediaCover.MediaCover> Images { get; set; }
        public List<MovieAlternateTitle> AlternateTitles { get; set; }
        public bool Monitored { get; set; }
        public string Path { get; set; }
        public int RootFolderId { get; set; }
        public int QualityProfileId { get; set; }
        public HashSet<int> Tags { get; set; }
        public string RootFolderPath { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastInfoSync { get; set; }

        public void ApplyLocalSettings(Movie otherMovie)
        {
            Monitored = otherMovie.Monitored;
            MinimumAvailability = otherMovie.MinimumAvailability;
            Path = otherMovie.Path;
            RootFolderId = otherMovie.RootFolderId;
            QualityProfileId = otherMovie.QualityProfileId;
            RootFolderPath = otherMovie.RootFolderPath;
            CollectionId = otherMovie.CollectionId;
            Tags = new HashSet<int>(otherMovie.Tags ?? new HashSet<int>());
        }

        public bool IsAvailable(int delay = 0)
        {
            DateTime minimumAvailabilityDate;

            if (MinimumAvailability is MovieStatusType.TBA or MovieStatusType.Announced)
            {
                minimumAvailabilityDate = DateTime.MinValue;
            }
            else if (MinimumAvailability == MovieStatusType.InCinemas && InCinemas.HasValue)
            {
                minimumAvailabilityDate = InCinemas.Value;
            }
            else if (PhysicalRelease.HasValue && DigitalRelease.HasValue)
            {
                minimumAvailabilityDate = new DateTime(
                    Math.Min(PhysicalRelease.Value.Ticks, DigitalRelease.Value.Ticks),
                    DateTimeKind.Utc);
            }
            else if (PhysicalRelease.HasValue)
            {
                minimumAvailabilityDate = PhysicalRelease.Value;
            }
            else if (DigitalRelease.HasValue)
            {
                minimumAvailabilityDate = DigitalRelease.Value;
            }
            else
            {
                minimumAvailabilityDate = InCinemas?.AddDays(90) ?? DateTime.MaxValue;
            }

            if (minimumAvailabilityDate == DateTime.MinValue ||
                minimumAvailabilityDate == DateTime.MaxValue)
            {
                return DateTime.UtcNow >= minimumAvailabilityDate;
            }

            return DateTime.UtcNow >= minimumAvailabilityDate.AddDays(delay);
        }

        public DateTime? GetReleaseDate()
        {
            if (MinimumAvailability is MovieStatusType.TBA or MovieStatusType.Announced)
            {
                return new[] { InCinemas, DigitalRelease, PhysicalRelease }
                    .Where(date => date.HasValue)
                    .Select(date => date.Value)
                    .DefaultIfEmpty()
                    .Min() is var date && date != default ? date : null;
            }

            if (MinimumAvailability == MovieStatusType.InCinemas && InCinemas.HasValue)
            {
                return InCinemas;
            }

            var released = new[] { DigitalRelease, PhysicalRelease }
                .Where(date => date.HasValue)
                .Select(date => date.Value)
                .ToList();

            if (released.Count > 0)
            {
                return released.Min();
            }

            return InCinemas?.AddDays(90);
        }

        public void UpdateStatus()
        {
            var now = DateTime.UtcNow;
            Status = MovieStatusType.Announced;

            if (InCinemas.HasValue && now > InCinemas.Value)
            {
                Status = MovieStatusType.InCinemas;

                if (!PhysicalRelease.HasValue &&
                    !DigitalRelease.HasValue &&
                    now > InCinemas.Value.AddDays(90))
                {
                    Status = MovieStatusType.Released;
                }
            }

            if ((PhysicalRelease.HasValue && now >= PhysicalRelease.Value) ||
                (DigitalRelease.HasValue && now >= DigitalRelease.Value))
            {
                Status = MovieStatusType.Released;
            }
        }

        public override string ToString()
        {
            return $"[{Id}][{ImdbId}][{Title}]";
        }
    }
}
