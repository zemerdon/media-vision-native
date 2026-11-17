using System.Collections.Generic;
using MediaVision.Core.RootFolders;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieRootFolderResource : RestResource
    {
        public string Path { get; set; }
        public bool Accessible { get; set; }
        public bool IsEmpty { get; set; }
        public long? FreeSpace { get; set; }
        public long? TotalSpace { get; set; }
        public List<UnmappedFolder> UnmappedFolders { get; set; }
    }
}
