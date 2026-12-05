using System.Collections.Generic;

namespace MediaVision.Api.V3.Movies
{
    public class MovieRenamePreviewResource
    {
        public int MovieId { get; set; }
        public int MovieFileId { get; set; }
        public string ExistingPath { get; set; }
        public string NewPath { get; set; }
    }

    public class MovieRenameRequestResource
    {
        public List<int> MovieFileIds { get; set; }
    }
}
