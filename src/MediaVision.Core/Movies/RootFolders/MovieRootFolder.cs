using System.Collections.Generic;
using MediaVision.Core.Datastore;
using MediaVision.Core.RootFolders;

namespace MediaVision.Core.Movies.RootFolders
{
    public class MovieRootFolder : ModelBase
    {
        public string Path { get; set; }
        public bool Accessible { get; set; }
        public bool IsEmpty { get; set; }
        public long? FreeSpace { get; set; }
        public long? TotalSpace { get; set; }
        public List<UnmappedFolder> UnmappedFolders { get; set; } = new List<UnmappedFolder>();
    }
}
