using System;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Logs
{
    public class LogFileResource : RestResource
    {
        public string Filename { get; set; }
        public long Size { get; set; }
        public DateTime LastWriteTime { get; set; }
        public string ContentsUrl { get; set; }
        public string DownloadUrl { get; set; }
    }
}
