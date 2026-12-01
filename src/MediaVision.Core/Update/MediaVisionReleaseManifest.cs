using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace MediaVision.Core.Update
{
    public class MediaVisionReleaseManifest
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonProperty("product")]
        public string Product { get; set; }

        [JsonProperty("repository")]
        public string Repository { get; set; }

        [JsonProperty("release")]
        public MediaVisionReleaseInfo Release { get; set; }

        [JsonProperty("artifacts")]
        public List<MediaVisionReleaseArtifact> Artifacts { get; set; } = new();

        [JsonProperty("containers")]
        public List<MediaVisionReleaseContainer> Containers { get; set; } = new();
    }

    public class MediaVisionReleaseInfo
    {
        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("tag")]
        public string Tag { get; set; }

        [JsonProperty("channel")]
        public string Channel { get; set; }

        [JsonProperty("commit")]
        public string Commit { get; set; }

        [JsonProperty("publishedAt")]
        public DateTime PublishedAt { get; set; }

        [JsonProperty("notesUrl")]
        public string NotesUrl { get; set; }
    }

    public class MediaVisionReleaseArtifact
    {
        [JsonProperty("component")]
        public string Component { get; set; }

        [JsonProperty("runtime")]
        public string Runtime { get; set; }

        [JsonProperty("os")]
        public string Os { get; set; }

        [JsonProperty("arch")]
        public string Arch { get; set; }

        [JsonProperty("libc")]
        public string Libc { get; set; }

        [JsonProperty("format")]
        public string Format { get; set; }

        [JsonProperty("fileName")]
        public string FileName { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("sha256")]
        public string Sha256 { get; set; }

        [JsonProperty("url")]
        public string Url { get; set; }
    }

    public class MediaVisionReleaseContainer
    {
        [JsonProperty("component")]
        public string Component { get; set; }

        [JsonProperty("image")]
        public string Image { get; set; }

        [JsonProperty("tag")]
        public string Tag { get; set; }

        [JsonProperty("digest")]
        public string Digest { get; set; }
    }
}
