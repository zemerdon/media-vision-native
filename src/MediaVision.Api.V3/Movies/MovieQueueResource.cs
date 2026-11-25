using System;
using System.Collections.Generic;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Download.TrackedDownloads;
using MediaVision.Core.Indexers;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieQueueResource : RestResource
    {
        public bool IsPending { get; set; }
        public PendingReleaseReason? PendingReason { get; set; }
        public int MovieId { get; set; }
        public string MovieTitle { get; set; }
        public int MovieYear { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public string DownloadId { get; set; }
        public string Category { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public string DownloadClient { get; set; }
        public bool DownloadClientHasPostImportCategory { get; set; }
        public string Indexer { get; set; }
        public DownloadItemStatus Status { get; set; }
        public TrackedDownloadStatus TrackedDownloadStatus { get; set; }
        public TrackedDownloadState State { get; set; }
        public List<TrackedDownloadStatusMessage> StatusMessages { get; set; }
        public long Size { get; set; }
        public long SizeLeft { get; set; }
        public TimeSpan? TimeLeft { get; set; }
        public string OutputPath { get; set; }
        public DateTime? Added { get; set; }
    }
}
