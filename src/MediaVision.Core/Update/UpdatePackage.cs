using System;

namespace MediaVision.Core.Update
{
    public class UpdatePackage
    {
        public Version Version { get; set; }
        public DateTime ReleaseDate { get; set; }
        public string FileName { get; set; }
        public long FileSize { get; set; }
        public string Url { get; set; }
        public long GitHubAssetId { get; set; }
        public UpdateChanges Changes { get; set; }
        public string Hash { get; set; }
        public string Branch { get; set; }
        public string ReleaseNotesUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string ContainerImage { get; set; }
        public string ContainerTag { get; set; }
        public string ContainerDigest { get; set; }
    }
}
