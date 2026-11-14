using System;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Movies.ExtraFiles
{
    public class MovieExtraFile : ModelBase
    {
        public int MovieId { get; set; }
        public int MovieFileId { get; set; }
        public string RelativePath { get; set; }
        public DateTime Added { get; set; }
        public DateTime LastUpdated { get; set; }
        public string Extension { get; set; }

        public override string ToString()
        {
            return $"[{Id}] {RelativePath}";
        }
    }
}
