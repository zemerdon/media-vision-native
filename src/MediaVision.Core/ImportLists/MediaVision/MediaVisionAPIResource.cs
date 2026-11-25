using System.Collections.Generic;

namespace MediaVision.Core.ImportLists.MediaVision
{
    public class MediaVisionSeries
    {
        public string Title { get; set; }
        public string SortTitle { get; set; }
        public int TvdbId { get; set; }
        public string Overview { get; set; }
        public List<MediaCover.MediaCover> Images { get; set; }
        public bool Monitored { get; set; }
        public int Year { get; set; }
        public string TitleSlug { get; set; }
        public int QualityProfileId { get; set; }
        public int LanguageProfileId { get; set; }
        public string RootFolderPath { get; set; }
        public List<MediaVisionSeason> Seasons { get; set; }
        public HashSet<int> Tags { get; set; }
    }

    public class MediaVisionProfile
    {
        public string Name { get; set; }
        public int Id { get; set; }
    }

    public class MediaVisionTag
    {
        public string Label { get; set; }
        public int Id { get; set; }
    }

    public class MediaVisionRootFolder
    {
        public string Path { get; set; }
        public int Id { get; set; }
    }

    public class MediaVisionSeason
    {
        public int SeasonNumber { get; set; }
        public bool Monitored { get; set; }
    }
}
