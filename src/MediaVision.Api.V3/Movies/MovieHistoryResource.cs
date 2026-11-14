using System;
using System.Collections.Generic;
using MediaVision.Core.Download.History;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieHistoryResource : RestResource
    {
        public int MovieId { get; set; }
        public string SourceTitle { get; set; }
        public DateTime Date { get; set; }
        public string DownloadId { get; set; }
        public DownloadHistoryEventType EventType { get; set; }
        public Dictionary<string, string> Data { get; set; }
        public int DownloadClientId { get; set; }
        public int IndexerId { get; set; }
    }

    public static class MovieHistoryResourceMapper
    {
        public static MovieHistoryResource ToResource(this DownloadHistory model)
        {
            if (model == null)
            {
                return null;
            }

            return new MovieHistoryResource
            {
                Id = model.Id,
                MovieId = model.MovieId,
                SourceTitle = model.SourceTitle,
                Date = model.Date,
                DownloadId = model.DownloadId,
                EventType = model.EventType,
                Data = model.Data,
                DownloadClientId = model.DownloadClientId,
                IndexerId = model.IndexerId
            };
        }
    }
}
